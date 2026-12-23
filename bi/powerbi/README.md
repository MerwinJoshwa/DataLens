# DataLens — Power BI Dashboard Deliverable

## 1. Prepare the Star Schema
Run:
```powershell
python bi/export_bi_tables.py
```
This outputs four normalized CSV tables to `bi/prepared/`:
- `fact_sales.csv`
- `dim_date.csv`
- `dim_store.csv`
- `dim_product.csv`

*(Alternatively, connect Power BI directly to PostgreSQL table `sales_records` filtered by `organization_id`, or export any forecast/report CSV from DataLens `/app/reports`.)*

## 2. Data Model Relationships (One-to-Many, Single Direction)
- `dim_date[date_key]` → `fact_sales[date_key]`
- `dim_store[store_id]` → `fact_sales[store_id]`
- `dim_product[product_id]` → `fact_sales[product_id]`

Mark `dim_date` as the Date Table on `date_key`.

## 3. Measures
Paste the measures from [dax-measures.dax](./dax-measures.dax) into a dedicated `_Measures` table.

## 4. Recommended Report Pages
1. **Executive Revenue Overview:** KPI cards (`Total Revenue`, `Gross Margin %`, `Revenue YoY %`, `Total Units`), Monthly Revenue vs Rolling 28D line/area chart, Region slicers.
2. **Product & Inventory Risk:** Matrix by Category → Product with `Total Revenue`, `Gross Margin %`, `Daily SKU Velocity`, and conditional badge on `Inventory Risk Tier`.
3. **Store Performance:** Horizontal bar chart by `store_name`, Region map/breakdown, Weekend vs Weekday revenue share.
4. **Forecast vs Actual:** Import a completed forecast CSV from DataLens and plot `actual_value` vs `predicted_value` with `lower_bound` / `upper_bound` error band.
