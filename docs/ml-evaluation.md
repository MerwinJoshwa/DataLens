# ML Pipeline & Evaluation Methodology

DataLens enforces strict anti-leakage time-series evaluation. **No metrics are hardcoded or fabricated** — every number displayed in the UI is calculated at runtime by `services/analytics/app/services/forecasting.py` and persisted in `forecast_runs`.

## Feature Engineering (Strictly Causal)
- **Daily lags:** `lag_1`, `lag_7`, `lag_14`, `lag_28`
- **Weekly lags:** `lag_1`, `lag_2`, `lag_4`, `lag_8`
- **Rolling stats:** `roll_mean_{short}`, `roll_std_{short}`, `roll_mean_{long}` computed on `series.shift(1)` so the current/future target is never included.
- **Calendar cyclical encoding:** `dow`, `is_weekend`, `day_of_month`, `month`, `sin_dow`, `cos_dow`, `sin_month`, `cos_month`.
- Multi-step horizon forecasting uses **recursive prediction**, feeding each predicted value back into the rolling history buffer.

## Models Compared on Identical Holdout Split
1. **Baseline:** Seasonal-naive (`t - 7` for daily, `t - 4` for weekly).
2. **Random Forest (`RandomForestRegressor`):** `n_estimators=160`, `max_depth=10`, `min_samples_leaf=2`.
3. **Gradient Boosting (`GradientBoostingRegressor`):** `n_estimators=180`, `learning_rate=0.05`, `max_depth=4`, `min_samples_leaf=2`.

## Metrics Reported
- **MAE** (Mean Absolute Error)
- **RMSE** (Root Mean Squared Error)
- **SMAPE** (Symmetric MAPE — bounded and safe around zero)
- **MAPE** (zero-actual observations excluded and explicitly counted in `mape_excluded_zero_count`)

## Anomaly Detection
- **Isolation Forest:** Multivariate features `[value, residual, z_score, day_of_week]`.
- **Robust Z-Score Baseline:** Trailing 14-period median + scaled MAD (`1.4826 * MAD`) so an earlier demand spike does not mask a subsequent stockout drop.
- **Traceable recommendations:** Rule-based operational guidance keyed to anomaly direction and segment.

## Reproduce Evaluation Locally on the Demo Dataset
```powershell
cd D:\DataLens\services\analytics
python -c "from pathlib import Path; from app.schemas.contracts import ForecastRequest; from app.services.forecasting import run_forecast; res = run_forecast(Path('../../data/sample/retail_sales_demo.csv'), ForecastRequest(storage_key='demo.csv', date_column='order_date', target_metric='revenue', model_type='GradientBoosting', horizon_days=30)); print(res.metrics_comparison)"
```
*(Paste the actual printed table here after executing locally in your environment.)*
