from __future__ import annotations

from datetime import date, timedelta
from pathlib import Path

import pandas as pd

from app.schemas.contracts import AnomalyDetectRequest, ReportRenderRequest
from app.services.anomalies import detect_anomalies
from app.services.reporting import render_report


def test_detect_anomalies_flags_planted_spike_and_drop(tmp_path: Path) -> None:
    csv_path = tmp_path / "anom.csv"
    start = date(2025, 1, 1)
    rows = []
    for i in range(60):
        val = 1000.0
        if i == 30:
            val = 3800.0  # spike
        elif i == 45:
            val = 120.0   # drop
        rows.append({"order_date": (start + timedelta(days=i)).isoformat(), "store_id": "S1", "revenue": val})
    pd.DataFrame(rows).to_csv(csv_path, index=False)

    z_res = detect_anomalies(
        csv_path,
        AnomalyDetectRequest(storage_key="anom.csv", metric="revenue", detector="ZScore", zscore_threshold=2.5),
    )
    flagged_dates = {e.detected_date for e in z_res.events}
    assert (start + timedelta(days=30)).isoformat() in flagged_dates
    assert (start + timedelta(days=45)).isoformat() in flagged_dates
    assert all(e.recommendation for e in z_res.events)

    iso_res = detect_anomalies(
        csv_path,
        AnomalyDetectRequest(storage_key="anom.csv", metric="revenue", detector="IsolationForest", contamination=0.05),
    )
    iso_dates = {e.detected_date for e in iso_res.events}
    assert (start + timedelta(days=30)).isoformat() in iso_dates


def test_render_pdf_and_csv_reports(tmp_path: Path) -> None:
    pdf_out = tmp_path / "report.pdf"
    csv_out = tmp_path / "report.csv"

    common = dict(
        title="Executive Revenue Summary",
        organization_name="Northwind Retail",
        dataset_name="Retail Sales Demo",
        report_type="ExecutiveSummary",
        generated_by="Analyst User",
        summary_metrics={"total_revenue": "$1,250,400", "anomalies_detected": 4},
        table_columns=["category", "revenue", "units"],
        table_rows=[
            {"category": "Electronics", "revenue": 640200, "units": 9400},
            {"category": "Grocery", "revenue": 290100, "units": 14100},
        ],
        highlights=["Electronics led revenue share at 51.2%."],
    )

    pdf_res = render_report(pdf_out, ReportRenderRequest(output_storage_key="r.pdf", format="PDF", **common))
    csv_res = render_report(csv_out, ReportRenderRequest(output_storage_key="r.csv", format="CSV", **common))

    assert pdf_out.exists() and pdf_res.file_size_bytes > 500
    assert pdf_out.read_bytes().startswith(b"%PDF")
    assert csv_out.exists() and csv_res.file_size_bytes > 20
    assert "Electronics,640200,9400" in csv_out.read_text(encoding="utf-8")
