from __future__ import annotations

import json
from pathlib import Path

import pandas as pd
import pytest
from fastapi import HTTPException

from app.schemas.contracts import ExploreRequest, ProfileRequest
from app.services.explorer import explore_dataset
from app.services.profiling import profile_and_normalize


def test_profile_csv_detects_duplicates_missing_and_retail_schema(tmp_path: Path) -> None:
    raw = tmp_path / "sales.csv"
    norm = tmp_path / "norm.csv"
    df = pd.DataFrame(
        [
            {"order_date": "2025-01-01", "store_id": "S1", "product_id": "P1", "category": "Tech", "quantity": 5, "unit_price": 100.0, "revenue": 500.0, "cost": 250.0},
            {"order_date": "2025-01-01", "store_id": "S1", "product_id": "P1", "category": "Tech", "quantity": 5, "unit_price": 100.0, "revenue": 500.0, "cost": 250.0},
            {"order_date": "2025-01-02", "store_id": "S1", "product_id": "P2", "category": "Home", "quantity": 3, "unit_price": 40.0, "revenue": 120.0, "cost": None},
            {"order_date": "2025-01-03", "store_id": "S2", "product_id": "P1", "category": "Tech", "quantity": 8, "unit_price": 100.0, "revenue": 800.0, "cost": 400.0},
        ]
    )
    df.to_csv(raw, index=False)

    res = profile_and_normalize(
        raw_path=raw,
        normalized_path=norm,
        request=ProfileRequest(
            storage_key="org/ds/raw.csv",
            file_format="CSV",
            normalized_storage_key="org/ds/norm.csv",
        ),
    )

    assert res.raw_row_count == 4
    assert res.duplicate_rows == 1
    assert res.row_count == 3
    assert res.missing_cell_count == 1
    assert res.is_retail_compatible is True
    assert res.detected_retail_mapping["revenue"] == "revenue"
    assert len(res.sales_rows) == 3
    assert 0 < res.quality_score < 100
    assert norm.exists()
    assert any(i.code == "DUPLICATE_ROWS" for i in res.issues)
    assert any(i.code in ("MISSING_VALUES", "HIGH_MISSING_RATE") and i.column == "cost" for i in res.issues)


def test_profile_json_wrapped_payload(tmp_path: Path) -> None:
    raw = tmp_path / "data.json"
    norm = tmp_path / "norm.csv"
    payload = {"records": [{"date": "2025-02-01", "sales": 125.5, "units": 4}, {"date": "2025-02-02", "sales": 210.0, "units": 7}]}
    raw.write_text(json.dumps(payload), encoding="utf-8")

    res = profile_and_normalize(
        raw_path=raw,
        normalized_path=norm,
        request=ProfileRequest(storage_key="a.json", file_format="JSON", normalized_storage_key="a.csv"),
    )
    assert res.row_count == 2
    assert res.is_retail_compatible is True
    assert res.detected_retail_mapping["order_date"] == "date"
    assert res.detected_retail_mapping["revenue"] == "sales"


def test_profile_empty_csv_raises_400(tmp_path: Path) -> None:
    raw = tmp_path / "empty.csv"
    raw.write_text("order_date,revenue\n", encoding="utf-8")
    with pytest.raises(HTTPException) as exc:
        profile_and_normalize(
            raw_path=raw,
            normalized_path=tmp_path / "norm.csv",
            request=ProfileRequest(storage_key="empty.csv", file_format="CSV", normalized_storage_key="norm.csv"),
        )
    assert exc.value.status_code == 400


def test_explore_search_filter_sort_and_stats(tmp_path: Path) -> None:
    csv_path = tmp_path / "norm.csv"
    pd.DataFrame(
        [
            {"order_date": "2025-01-01", "category": "Electronics", "quantity": 10, "revenue": 1000.0},
            {"order_date": "2025-01-02", "category": "Grocery", "quantity": 20, "revenue": 400.0},
            {"order_date": "2025-01-03", "category": "Electronics", "quantity": 5, "revenue": 500.0},
            {"order_date": "2025-01-04", "category": "Electronics", "quantity": 15, "revenue": 1500.0},
        ]
    ).to_csv(csv_path, index=False)

    res = explore_dataset(
        csv_path,
        ExploreRequest(
            storage_key="norm.csv",
            page=1,
            page_size=2,
            sort_by="revenue",
            sort_dir="desc",
            filters={"category": "Electronics"},
            include_stats=True,
        ),
    )

    assert res.total_rows == 4
    assert res.filtered_rows == 3
    assert len(res.rows) == 2
    assert res.rows[0]["revenue"] == 1500.0
    assert res.stats is not None
    assert "revenue" in res.stats.numeric_columns
    assert "quantity" in res.stats.correlations["revenue"]
    assert res.stats.correlations["revenue"]["quantity"] == pytest.approx(1.0, abs=1e-4)
