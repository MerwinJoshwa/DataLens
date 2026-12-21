from __future__ import annotations

import math
from datetime import timedelta
from pathlib import Path

import numpy as np
import pandas as pd
from fastapi import HTTPException, status
from sklearn.ensemble import GradientBoostingRegressor, RandomForestRegressor
from sklearn.metrics import mean_absolute_error, root_mean_squared_error

from app.schemas.contracts import (
    FeatureImportanceItem,
    ForecastRequest,
    ForecastResponse,
    ModelEvaluation,
    PredictionPoint,
)
from app.services.explorer import apply_filters_and_search
from app.services.profiling import load_dataframe


def _compute_metrics(y_true: np.ndarray, y_pred: np.ndarray, model_type: str) -> ModelEvaluation:
    mae = float(mean_absolute_error(y_true, y_pred))
    rmse = float(root_mean_squared_error(y_true, y_pred))

    nonzero_mask = np.abs(y_true) > 1e-9
    excluded_zeros = int((~nonzero_mask).sum())
    if nonzero_mask.any():
        mape: float | None = float(
            np.mean(np.abs((y_true[nonzero_mask] - y_pred[nonzero_mask]) / y_true[nonzero_mask])) * 100.0
        )
        mape = round(mape, 4)
    else:
        mape = None

    denom = np.abs(y_true) + np.abs(y_pred)
    safe_denom = np.where(denom < 1e-9, 1.0, denom)
    smape = float(np.mean(np.where(denom < 1e-9, 0.0, 2.0 * np.abs(y_true - y_pred) / safe_denom)) * 100.0)

    return ModelEvaluation(
        model_type=model_type,
        mae=round(mae, 4),
        rmse=round(rmse, 4),
        mape=mape,
        mape_excluded_zero_count=excluded_zeros,
        smape=round(smape, 4),
    )


def _calendar_features(ts: pd.Timestamp) -> dict[str, float]:
    dow = float(ts.dayofweek)
    month = float(ts.month)
    return {
        "dow": dow,
        "is_weekend": 1.0 if ts.dayofweek >= 5 else 0.0,
        "day_of_month": float(ts.day),
        "month": month,
        "sin_dow": math.sin(2 * math.pi * dow / 7.0),
        "cos_dow": math.cos(2 * math.pi * dow / 7.0),
        "sin_month": math.sin(2 * math.pi * (month - 1.0) / 12.0),
        "cos_month": math.cos(2 * math.pi * (month - 1.0) / 12.0),
    }


def _build_lag_features(series: pd.Series, granularity: str) -> pd.DataFrame:
    """Strictly causal feature engineering: all lags and rolling windows use shift(1)."""
    shifted = series.shift(1)
    if granularity == "weekly":
        lags = [1, 2, 4, 8]
        short_w, long_w = 4, 8
    else:
        lags = [1, 7, 14, 28]
        short_w, long_w = 7, 28

    feats: dict[str, pd.Series] = {}
    for lag in lags:
        feats[f"lag_{lag}"] = series.shift(lag)

    feats[f"roll_mean_{short_w}"] = shifted.rolling(short_w, min_periods=1).mean()
    feats[f"roll_std_{short_w}"] = shifted.rolling(short_w, min_periods=1).std().fillna(0.0)
    feats[f"roll_mean_{long_w}"] = shifted.rolling(long_w, min_periods=1).mean()

    cal_rows = [_calendar_features(ts) for ts in series.index]
    cal_df = pd.DataFrame(cal_rows, index=series.index)
    out = pd.concat([pd.DataFrame(feats, index=series.index), cal_df], axis=1)
    return out


def _single_step_features(history: list[float], target_ts: pd.Timestamp, granularity: str) -> dict[str, float]:
    n = len(history)
    if granularity == "weekly":
        lags = [1, 2, 4, 8]
        short_w, long_w = 4, 8
    else:
        lags = [1, 7, 14, 28]
        short_w, long_w = 7, 28

    row: dict[str, float] = {}
    for lag in lags:
        row[f"lag_{lag}"] = history[-lag] if n >= lag else history[0]

    recent_short = history[-short_w:] if n >= short_w else history
    recent_long = history[-long_w:] if n >= long_w else history
    row[f"roll_mean_{short_w}"] = float(np.mean(recent_short))
    row[f"roll_std_{short_w}"] = float(np.std(recent_short, ddof=1)) if len(recent_short) > 1 else 0.0
    row[f"roll_mean_{long_w}"] = float(np.mean(recent_long))
    row.update(_calendar_features(target_ts))
    return row


def _prepare_time_series(
    df: pd.DataFrame,
    date_column: str,
    target_metric: str,
    granularity: str,
    filters: dict[str, str],
) -> pd.Series:
    if date_column not in df.columns:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=f"Date column '{date_column}' not found in dataset.",
        )
    if target_metric not in df.columns:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=f"Target metric '{target_metric}' not found in dataset.",
        )

    filtered = apply_filters_and_search(df, filters=filters)
    if filtered.empty:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="No rows match the selected forecast filters.",
        )

    dates = pd.to_datetime(filtered[date_column], errors="coerce", format="mixed")
    values = pd.to_numeric(filtered[target_metric], errors="coerce")
    ts_df = pd.DataFrame({"date": dates, "value": values}).dropna()
    if ts_df.empty:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Dataset has no valid date/numeric target pairs for forecasting.",
        )

    ts_df = ts_df.set_index("date").sort_index()
    rule = "W-MON" if granularity == "weekly" else "D"
    series = ts_df["value"].resample(rule).sum().astype(float)
    series = series.fillna(0.0)

    min_points = 16 if granularity == "weekly" else 42
    if len(series) < min_points:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=f"Need at least {min_points} {granularity} observations to run time-based validation (found {len(series)}).",
        )
    return series


def _predict_baseline(series: pd.Series, train_end_idx: int, seasonal_period: int) -> np.ndarray:
    """Seasonal naive baseline using strictly historical values."""
    preds: list[float] = []
    values = series.to_numpy(dtype=float)
    for idx in range(train_end_idx, len(values)):
        if idx >= seasonal_period:
            preds.append(float(values[idx - seasonal_period]))
        else:
            preds.append(float(np.mean(values[max(0, idx - 7) : idx])))
    return np.array(preds, dtype=float)


def _forecast_future_baseline(history: list[float], steps: int, seasonal_period: int) -> np.ndarray:
    buf = list(history)
    preds: list[float] = []
    for _ in range(steps):
        val = buf[-seasonal_period] if len(buf) >= seasonal_period else float(np.mean(buf[-7:]))
        val = max(0.0, float(val))
        preds.append(val)
        buf.append(val)
    return np.array(preds, dtype=float)


def run_forecast(path: Path, request: ForecastRequest) -> ForecastResponse:
    df = load_dataframe(path)
    series = _prepare_time_series(
        df=df,
        date_column=request.date_column,
        target_metric=request.target_metric,
        granularity=request.granularity,
        filters=request.filters,
    )

    seasonal_period = 4 if request.granularity == "weekly" else 7
    warmup = 8 if request.granularity == "weekly" else 28
    features_df = _build_lag_features(series, request.granularity)
    model_df = features_df.iloc[warmup:].copy()
    target_series = series.iloc[warmup:].copy()

    # Handle case where series is long enough for min_points but close to warmup
    if len(model_df) < 12:
        warmup = max(2, seasonal_period)
        model_df = features_df.iloc[warmup:].copy()
        target_series = series.iloc[warmup:].copy()

    # Strictly chronological split (never shuffled)
    n_total = len(model_df)
    test_size = max(4, min(int(round(n_total * request.test_ratio)), n_total - 8))
    split_idx = n_total - test_size

    X_train = model_df.iloc[:split_idx]
    y_train = target_series.iloc[:split_idx]
    X_test = model_df.iloc[split_idx:]
    y_test = target_series.iloc[split_idx:]

    # Baseline on exact same holdout timestamps
    baseline_train_end = warmup + split_idx
    baseline_holdout = _predict_baseline(series, baseline_train_end, seasonal_period)
    baseline_eval = _compute_metrics(y_test.to_numpy(dtype=float), baseline_holdout, "Baseline")

    models = {
        "RandomForest": RandomForestRegressor(
            n_estimators=160,
            max_depth=10,
            min_samples_leaf=2,
            random_state=42,
            n_jobs=-1,
        ),
        "GradientBoosting": GradientBoostingRegressor(
            n_estimators=180,
            learning_rate=0.05,
            max_depth=4,
            min_samples_leaf=2,
            random_state=42,
        ),
    }

    evaluations: list[ModelEvaluation] = [baseline_eval]
    holdout_preds_map: dict[str, np.ndarray] = {"Baseline": baseline_holdout}
    fitted_models: dict[str, RandomForestRegressor | GradientBoostingRegressor] = {}

    for name, model in models.items():
        model.fit(X_train, y_train)
        pred = np.maximum(0.0, model.predict(X_test))
        holdout_preds_map[name] = pred
        fitted_models[name] = model
        evaluations.append(_compute_metrics(y_test.to_numpy(dtype=float), pred, name))

    selected_name = request.model_type
    selected_eval = next(e for e in evaluations if e.model_type == selected_name)
    selected_holdout = holdout_preds_map[selected_name]

    # Empirical residual std from holdout predictions for uncertainty bands (90% ~ 1.645 * std)
    residuals = y_test.to_numpy(dtype=float) - selected_holdout
    resid_std = float(np.std(residuals, ddof=1)) if len(residuals) > 1 else max(0.0, float(np.mean(np.abs(residuals))))

    # Refit selected ML model on ALL observed history before forecasting the future horizon
    horizon_steps = (
        max(1, int(math.ceil(request.horizon_days / 7.0)))
        if request.granularity == "weekly"
        else request.horizon_days
    )
    step_delta = timedelta(days=7 if request.granularity == "weekly" else 1)
    last_ts = series.index[-1]
    history = series.to_list()
    feature_cols = list(model_df.columns)

    feature_importances: list[FeatureImportanceItem] = []
    if selected_name == "Baseline":
        future_preds = _forecast_future_baseline(history, horizon_steps, seasonal_period)
    else:
        final_model = models[selected_name]
        final_model.fit(model_df, target_series)
        raw_imp = getattr(final_model, "feature_importances_", None)
        if raw_imp is not None:
            pairs = sorted(zip(feature_cols, raw_imp), key=lambda x: x[1], reverse=True)[:8]
            feature_importances = [
                FeatureImportanceItem(feature=feat, importance=round(float(val), 4)) for feat, val in pairs
            ]

        future_list: list[float] = []
        recursive_history = list(history)
        for step in range(1, horizon_steps + 1):
            next_ts = last_ts + step_delta * step
            feat_row = _single_step_features(recursive_history, next_ts, request.granularity)
            X_next = pd.DataFrame([feat_row])[feature_cols]
            pred_val = max(0.0, float(final_model.predict(X_next)[0]))
            future_list.append(pred_val)
            recursive_history.append(pred_val)
        future_preds = np.array(future_list, dtype=float)

    predictions: list[PredictionPoint] = []
    # Include holdout predictions so UI can chart Forecast vs Actual directly
    for idx, ts in enumerate(y_test.index):
        pred_val = float(selected_holdout[idx])
        actual_val = float(y_test.iloc[idx])
        band = 1.645 * resid_std
        predictions.append(
            PredictionPoint(
                target_date=ts.strftime("%Y-%m-%d"),
                segment_key=request.segment_key,
                actual_value=round(actual_val, 2),
                predicted_value=round(pred_val, 2),
                lower_bound=round(max(0.0, pred_val - band), 2),
                upper_bound=round(pred_val + band, 2),
                is_holdout=True,
            )
        )

    # Append future horizon predictions with modestly widening uncertainty band
    for step in range(1, horizon_steps + 1):
        next_ts = last_ts + step_delta * step
        pred_val = float(future_preds[step - 1])
        width_scale = 1.0 + 0.04 * math.sqrt(step)
        band = 1.645 * resid_std * width_scale
        predictions.append(
            PredictionPoint(
                target_date=next_ts.strftime("%Y-%m-%d"),
                segment_key=request.segment_key,
                actual_value=None,
                predicted_value=round(pred_val, 2),
                lower_bound=round(max(0.0, pred_val - band), 2),
                upper_bound=round(pred_val + band, 2),
                is_holdout=False,
            )
        )

    notes = [
        f"Chronological train/test split: trained on {len(X_train)} {request.granularity} points, evaluated on {len(X_test)} holdout points (no shuffling).",
        "All lag and rolling features use strictly causal .shift(1) windows to prevent future data leakage.",
        "Prediction intervals represent +/- 1.645 x holdout residual std, gently widened over forecast horizon.",
    ]
    if selected_eval.mape_excluded_zero_count > 0:
        notes.append(
            f"MAPE excluded {selected_eval.mape_excluded_zero_count} zero-actual observation(s); SMAPE is reported alongside."
        )

    return ForecastResponse(
        selected_model=selected_name,
        target_metric=request.target_metric,
        granularity=request.granularity,
        horizon_days=request.horizon_days,
        train_start=X_train.index[0].strftime("%Y-%m-%d"),
        train_end=X_train.index[-1].strftime("%Y-%m-%d"),
        test_start=X_test.index[0].strftime("%Y-%m-%d"),
        test_end=X_test.index[-1].strftime("%Y-%m-%d"),
        train_points=int(len(X_train)),
        test_points=int(len(X_test)),
        mae=selected_eval.mae,
        rmse=selected_eval.rmse,
        mape=selected_eval.mape,
        smape=selected_eval.smape,
        baseline_mae=baseline_eval.mae,
        metrics_comparison=evaluations,
        feature_importances=feature_importances,
        predictions=predictions,
        methodology_notes=notes,
    )
