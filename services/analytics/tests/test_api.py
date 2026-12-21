from __future__ import annotations

from pathlib import Path

from fastapi.testclient import TestClient

from app.core.config import Settings, get_settings
from app.main import app


def _make_client(tmp_path: Path) -> TestClient:
    test_settings = Settings(
        service_key="test-secret-key",
        storage_root=str(tmp_path),
        require_service_key=True,
    )
    app.dependency_overrides[get_settings] = lambda: test_settings
    return TestClient(app)


def test_health_endpoint_is_public(tmp_path: Path) -> None:
    client = _make_client(tmp_path)
    try:
        resp = client.get("/health")
        assert resp.status_code == 200
        assert resp.json()["status"] == "ok"
    finally:
        app.dependency_overrides.clear()


def test_internal_endpoint_rejects_missing_service_key(tmp_path: Path) -> None:
    client = _make_client(tmp_path)
    try:
        resp = client.post(
            "/internal/v1/datasets/explore",
            json={"storage_key": "org/ds/norm.csv"},
        )
        assert resp.status_code == 401
    finally:
        app.dependency_overrides.clear()


def test_path_traversal_blocked(tmp_path: Path) -> None:
    client = _make_client(tmp_path)
    try:
        resp = client.post(
            "/internal/v1/datasets/explore",
            headers={"X-Service-Key": "test-secret-key"},
            json={"storage_key": "../../etc/passwd"},
        )
        assert resp.status_code == 400
    finally:
        app.dependency_overrides.clear()


def test_end_to_end_profile_on_demo_dataset(tmp_path: Path) -> None:
    demo_csv = Path(__file__).resolve().parents[3] / "data" / "sample" / "retail_sales_demo.csv"
    assert demo_csv.exists()
    target = tmp_path / "org1" / "ds1" / "raw.csv"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(demo_csv.read_bytes())

    client = _make_client(tmp_path)
    try:
        headers = {"X-Service-Key": "test-secret-key"}
        prof = client.post(
            "/internal/v1/datasets/profile",
            headers=headers,
            json={
                "storage_key": "org1/ds1/raw.csv",
                "file_format": "CSV",
                "normalized_storage_key": "org1/ds1/norm.csv",
            },
        )
        assert prof.status_code == 200, prof.text
        data = prof.json()
        assert data["is_retail_compatible"] is True
        assert data["duplicate_rows"] == 18
        assert data["missing_cell_count"] > 0

        fc = client.post(
            "/internal/v1/forecasts/run",
            headers=headers,
            json={
                "storage_key": "org1/ds1/norm.csv",
                "date_column": "order_date",
                "target_metric": "revenue",
                "model_type": "GradientBoosting",
                "granularity": "daily",
                "horizon_days": 30,
            },
        )
        assert fc.status_code == 200, fc.text
        fc_data = fc.json()
        assert len(fc_data["metrics_comparison"]) == 3
        assert fc_data["train_end"] < fc_data["test_start"]

        anom = client.post(
            "/internal/v1/anomalies/detect",
            headers=headers,
            json={
                "storage_key": "org1/ds1/norm.csv",
                "date_column": "order_date",
                "metric": "revenue",
                "detector": "IsolationForest",
                "contamination": 0.02,
            },
        )
        assert anom.status_code == 200, anom.text
        assert anom.json()["anomaly_count"] > 0
    finally:
        app.dependency_overrides.clear()
