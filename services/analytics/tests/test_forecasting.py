from __future__ import annotations

from datetime import date, timedelta
from pathlib import Path

import numpy as np
import pandas as pd
import pytest
from fastapi import HTTPException

from app.schemas.contracts import ForecastRequest
from app.services.forecasting import _build_lag_features, run_forecast


def _write_synthetic_series(path: Path, days: int = 180) -> None:
    rng = np.random.default_rng(7)
    start = date(2025, 1, 1)
    rows = []
    for i in range(days):
        d = start + timedelta(days=i)
        weekly = 1.25 if d.weekday() >= 5 else 1.0
        rev = round((500 + i * 1.8) * weekly + float(rng.normal(0, 25)), 2)
        rows.append({"order_date": d.isoformat(), "revenue": max(0.0, rev), "quantity": max(1, int(rev / 25))})
    pd.DataFrame(rows).to_csv(path, index=False)


def test_lag_features_are_strictly_causal() -> None:
    idx = pd.date_range("2025-01-01", periods=40, freq="D")
    series = pd.Series(np.arange(1, 41, dtype=float), index=idx)
    feats_before = _build_lag_features(series, "daily")

    # Mutate future timestamp (last row) drastically; earlier rows MUST be identical
    mutated = series.copy()
    mutated.iloc[-1] = 999999.0
    feats_after = _build_lag_features(mutated, "daily")

    pd.testing.assert_frame_equal(feats_before.iloc[:-1], feats_after.iloc[:-1])
    # And the last row's own features MUST NOT see its own value (lag_1 == 39, not 999999)
    assert feats_after["lag_1"].iloc[-1] == 39.0
    pd.testing.assert_series_equal(feats_before.iloc[-1], feats_after.iloc[-1])


def test_run_forecast_compares_models_chronologically(tmp_path: Path) -> None:
    csv_path = tmp_path / "series.csv"
    _write_synthetic_series(csv_path, days=180)

    res = run_forecast(
        csv_path,
        ForecastRequest(
            storage_key="series.csv",
            date_column="order_date",
            target_metric="revenue",
            model_type="GradientBoosting",
            granularity="daily",
            horizon_days=14,
            test_ratio=0.2,
        ),
    )

    assert res.train_end < res.test_start
    assert {e.model_type for e in res.metrics_comparison} == {"Baseline", "RandomForest", "GradientBoosting"}
    holdout_pts = [p for p in res.predictions if p.is_holdout]
    future_pts = [p for p in res.predictions if not p.is_holdout]
    assert len(holdout_pts) == res.test_points
    assert len(future_pts) == 14
    assert all(p.actual_value is not None for p in holdout_pts)
    assert all(p.actual_value is None for p in future_pts)
    assert all(p.lower_bound <= p.predicted_value <= p.upper_bound for p in future_pts)
    assert len(res.feature_importances) > 0


def test_run_forecast_short_series_raises_400(tmp_path: Path) -> None:
    csv_path = tmp_path / "short.csv"
    _write_synthetic_series(csv_path, days=15)
    with pytest.raises(HTTPException) as exc:
        run_forecast(
            csv_path,
            ForecastRequest(storage_key="short.csv", date_column="order_date", target_metric="revenue"),
        )
    assert exc.value.status_code == 400


def test_run_forecast_handles_zero_actuals_for_mape(tmp_path: Path) -> None:
    csv_path = tmp_path / "zeros.csv"
    start = date(2025, 1, 1)
    rows = [
        {"order_date": (start + timedelta(days=i)).isoformat(), "revenue": 0.0 if i % 10 == 0 else 200.0}
        for i in range(90)
    ]
    pd.DataFrame(rows).to_csv(csv_path, index=False)

    res = run_forecast(
        csv_path,
        ForecastRequest(storage_key="zeros.csv", date_column="order_date", target_metric="revenue", model_type="RandomForest"),
    )
    rf_eval = next(e for e in res.metrics_comparison if e.model_type == "RandomForest")
    assert rf_eval.mape_excluded_zero_count >= 1
    assert np.isfinite(rf_eval.smape)
