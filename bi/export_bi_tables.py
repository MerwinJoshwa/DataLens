"""Export star-schema CSV tables prepared for Microsoft Power BI and Tableau Public.

Usage:
    python bi/export_bi_tables.py
"""

from __future__ import annotations

from pathlib import Path

import pandas as pd

ROOT = Path(__file__).resolve().parents[1]
SOURCE_CSV = ROOT / "data" / "sample" / "retail_sales_demo.csv"
OUT_DIR = ROOT / "bi" / "prepared"


def export_star_schema(source_csv: Path = SOURCE_CSV, out_dir: Path = OUT_DIR) -> None:
    df = pd.read_csv(source_csv)
    df = df.drop_duplicates().copy()
    df["order_date"] = pd.to_datetime(df["order_date"], errors="coerce")
    df = df.dropna(subset=["order_date"])

    # Fill minor missing cost/discount cleanly for BI model consistency
    df["discount"] = pd.to_numeric(df["discount"], errors="coerce").fillna(0.0)
    if "cost" in df.columns:
        df["cost"] = pd.to_numeric(df["cost"], errors="coerce")
        df["cost"] = df["cost"].fillna(df["cost"].median())
    if "region" in df.columns:
        df["region"] = df["region"].fillna("Unknown")

    out_dir.mkdir(parents=True, exist_ok=True)

    # Dimension: Calendar / Date
    dates = pd.date_range(df["order_date"].min(), df["order_date"].max(), freq="D")
    dim_date = pd.DataFrame(
        {
            "date_key": dates.strftime("%Y-%m-%d"),
            "year": dates.year,
            "quarter": "Q" + dates.quarter.astype(str),
            "month_num": dates.month,
            "month_name": dates.strftime("%B"),
            "week_num": dates.isocalendar().week.astype(int),
            "day_of_week": dates.strftime("%A"),
            "is_weekend": (dates.dayofweek >= 5).astype(int),
        }
    )
    dim_date.to_csv(out_dir / "dim_date.csv", index=False)

    # Dimension: Store
    dim_store = (
        df[["store_id", "store_name", "region"]]
        .drop_duplicates(subset=["store_id"])
        .sort_values("store_id")
    )
    dim_store.to_csv(out_dir / "dim_store.csv", index=False)

    # Dimension: Product
    dim_product = (
        df[["product_id", "product_name", "category", "unit_price"]]
        .drop_duplicates(subset=["product_id"])
        .sort_values("product_id")
    )
    dim_product.to_csv(out_dir / "dim_product.csv", index=False)

    # Fact: Sales
    fact_sales = df[
        [
            "order_date",
            "store_id",
            "product_id",
            "quantity",
            "unit_price",
            "discount",
            "revenue",
            "cost",
            "is_promotion",
        ]
    ].copy()
    fact_sales["date_key"] = fact_sales["order_date"].dt.strftime("%Y-%m-%d")
    fact_sales["gross_profit"] = (fact_sales["revenue"] - fact_sales["cost"]).round(2)
    fact_sales = fact_sales.drop(columns=["order_date"])
    fact_sales.to_csv(out_dir / "fact_sales.csv", index=False)

    print(f"Exported star-schema BI tables to {out_dir}")


if __name__ == "__main__":
    export_star_schema()
