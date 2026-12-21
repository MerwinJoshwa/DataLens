from __future__ import annotations

from pathlib import Path

import numpy as np
import pandas as pd
from fastapi import HTTPException, status
from sklearn.ensemble import IsolationForest

from app.schemas.contracts import (
    AnomalyDetectRequest,
    AnomalyDetectResponse,
    AnomalyEventOut,
)
from app.services.explorer import apply_filters_and_search
from app.services.profiling import load_dataframe


def _classify_severity(abs_deviation_pct: float) -> str:
    if abs_deviation_pct >= 120:
        return "Critical"
    if abs_deviation_pct >= 75:
        return "High"
    if abs_deviation_pct >= 45:
        return "Medium"
    return "Low"


def _build_explanation_and_recommendation(
    metric: str,
    segment_key: str,
    observed: float,
    expected: float,
    deviation_pct: float,
    detector: str,
) -> tuple[str, str]:
    direction = "above" if observed >= expected else "below"
    scope = f"for {segment_key}" if segment_key != "all" else "across all segments"
    explanation = (
        f"{metric.title()} of {observed:,.2f} {scope} was {abs(deviation_pct):.1f}% {direction} "
        f"the trailing expected baseline ({expected:,.2f}), flagged by {detector}."
    )
    if observed >= expected:
        recommendation = (
            f"Verify promotional lift or bulk orders {scope}. Confirm safety stock coverage "
            "and check whether the spike reflects a repeatable demand driver."
        )
    else:
        recommendation = (
            f"Audit inventory availability, pricing changes, or POS/data-feed gaps {scope}. "
            "Trigger replenishment review if a stockout is confirmed."
        )
    return explanation, recommendation


def detect_anomalies(path: Path, request: AnomalyDetectRequest) -> AnomalyDetectResponse:
    df = load_dataframe(path)
    if request.date_column not in df.columns or request.metric not in df.columns:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=f"Required columns ('{request.date_column}', '{request.metric}') not found.",
        )

    filtered = apply_filters_and_search(df, filters=request.filters)
    dates = pd.to_datetime(filtered[request.date_column], errors="coerce", format="mixed")
    values = pd.to_numeric(filtered[request.metric], errors="coerce")

    work = pd.DataFrame({"date": dates, "value": values})
    if request.group_by and request.group_by in filtered.columns:
        work["segment"] = filtered[request.group_by].astype(str).fillna("unknown")
    else:
        work["segment"] = "all"

    work = work.dropna(subset=["date", "value"])
    if work.empty:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="No valid observations available for anomaly detection.",
        )

    grouped = (
        work.groupby(["segment", "date"], as_index=False)["value"]
        .sum()
        .sort_values(["segment", "date"])
    )

    events: list[AnomalyEventOut] = []
    evaluated_points = 0

    for segment_key, seg_df in grouped.groupby("segment"):
        seg_df = seg_df.sort_values("date").reset_index(drop=True)
        if len(seg_df) < 10:
            continue

        evaluated_points += int(len(seg_df))
        vals = seg_df["value"].to_numpy(dtype=float)
        # Causal trailing robust baseline using median + scaled MAD (prevents a prior spike from masking a later drop)
        rolling_med = seg_df["value"].shift(1).rolling(14, min_periods=3).median()
        global_med = float(np.median(vals))
        rolling_med = rolling_med.fillna(global_med)
        abs_dev = (seg_df["value"].shift(1) - rolling_med).abs()
        rolling_mad = abs_dev.rolling(14, min_periods=3).median() * 1.4826
        global_mad = float(np.median(np.abs(vals - global_med))) * 1.4826
        # Fallback scale when baseline window is completely flat
        fallback_scale = max(global_mad, abs(global_med) * 0.05, 1.0)
        scale_arr = np.where(
            rolling_mad.to_numpy(dtype=float) > 1e-6,
            rolling_mad.to_numpy(dtype=float),
            fallback_scale,
        )

        expected_arr = rolling_med.to_numpy(dtype=float)
        residual_ratio = np.where(
            np.abs(expected_arr) > 1e-9,
            (vals - expected_arr) / expected_arr,
            0.0,
        )
        z_scores = (vals - expected_arr) / scale_arr

        if request.detector == "IsolationForest":
            X = np.column_stack(
                [
                    vals,
                    vals - expected_arr,
                    z_scores,
                    seg_df["date"].dt.dayofweek.to_numpy(dtype=float),
                ]
            )
            iso = IsolationForest(
                contamination=request.contamination,
                random_state=42,
                n_estimators=150,
            )
            labels = iso.fit_predict(X)
            scores = -iso.decision_function(X)
            flagged_indices = np.where(labels == -1)[0]
        else:
            scores = np.abs(z_scores)
            flagged_indices = np.where(scores >= request.zscore_threshold)[0]

        for idx in flagged_indices:
            obs = float(vals[idx])
            exp = float(expected_arr[idx])
            dev_pct = float(residual_ratio[idx] * 100.0) if abs(exp) > 1e-9 else (100.0 if obs > 0 else 0.0)
            sev = _classify_severity(abs(dev_pct))
            explanation, recommendation = _build_explanation_and_recommendation(
                metric=request.metric,
                segment_key=str(segment_key),
                observed=obs,
                expected=exp,
                deviation_pct=dev_pct,
                detector=request.detector,
            )
            events.append(
                AnomalyEventOut(
                    detected_date=seg_df.loc[idx, "date"].strftime("%Y-%m-%d"),
                    metric=request.metric,
                    segment_key=str(segment_key),
                    observed_value=round(obs, 2),
                    expected_value=round(exp, 2),
                    deviation_pct=round(dev_pct, 2),
                    severity=sev,  # type: ignore[arg-type]
                    detector=request.detector,
                    score=round(float(scores[idx]), 4),
                    explanation=explanation,
                    recommendation=recommendation,
                )
            )

    events.sort(key=lambda e: ({"Critical": 4, "High": 3, "Medium": 2, "Low": 1}[e.severity], abs(e.deviation_pct)), reverse=True)
    return AnomalyDetectResponse(
        detector=request.detector,
        metric=request.metric,
        evaluated_points=evaluated_points,
        anomaly_count=len(events),
        events=events,
    )
