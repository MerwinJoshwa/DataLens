# DataLens — Tableau Public Deliverable

## 1. Data Connection
1. Generate star-schema exports:
   ```powershell
   python bi/export_bi_tables.py
   ```
2. Open **Tableau Public** (or Tableau Desktop) → **Connect → Text File** → select `bi/prepared/fact_sales.csv`.
3. Add logical relationships on the Data Source canvas:
   - `fact_sales.date_key = dim_date.date_key`
   - `fact_sales.store_id = dim_store.store_id`
   - `fact_sales.product_id = dim_product.product_id`

## 2. Calculated Fields
```text
Gross Margin %:
SUM([gross_profit]) / NULLIF(SUM([revenue]), 0)

Avg Revenue per Transaction:
SUM([revenue]) / COUNT([fact_sales.csv])

Daily Velocity:
SUM([quantity]) / COUNTD([date_key])

Promo Flag Label:
IF [is_promotion] = 1 THEN "Promotional" ELSE "Baseline" END

Forecast Error (when joining forecast CSV):
ABS([actual_value] - [predicted_value])
```

## 3. Recommended Story / Dashboards
- **Dashboard 1 — Revenue & Margin Pulse:** Monthly revenue trend, margin %, promo vs baseline split.
- **Dashboard 2 — Store & Product Matrix:** Store comparison bar chart, category heatmap, inventory velocity scatter plot.
- **Dashboard 3 — Forecast vs Actual:** Dual-axis line chart with shaded confidence band (`lower_bound` / `upper_bound`).
