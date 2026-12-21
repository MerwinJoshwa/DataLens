"""Generate a reproducible, documented retail sales dataset for DataLens demos.

This dataset is explicitly synthetic/demo data with:
- 24 months of daily store x SKU sales transactions
- Trend, weekly seasonality, annual holiday seasonality, and promotional lift
- A small, intentional set of missing values and duplicate rows (for data quality demos)
- Planted demand spikes and stockout-like drops (for anomaly detection verification)

Usage:
    python data/sample/generate_retail_data.py
"""

from __future__ import annotations

import csv
import math
import random
from datetime import date, timedelta
from pathlib import Path

SEED = 42
START_DATE = date(2024, 1, 1)
END_DATE = date(2025, 12, 31)

STORES = [
    ("STR-001", "Downtown Flagship", "Northeast"),
    ("STR-002", "Harbor Mall", "Northeast"),
    ("STR-003", "Midtown Plaza", "Midwest"),
    ("STR-004", "Oakridge Center", "West"),
    ("STR-005", "Lakeside Market", "South"),
]

PRODUCTS = [
    ("SKU-101", "Wireless Earbuds Pro", "Electronics", 79.99, 38.00, 1.0),
    ("SKU-102", "USB-C Fast Charger", "Electronics", 29.99, 10.50, 1.4),
    ("SKU-103", "Bluetooth Speaker Mini", "Electronics", 54.99, 25.00, 0.8),
    ("SKU-201", "Thermal Travel Mug", "Home & Kitchen", 24.99, 8.75, 1.3),
    ("SKU-202", "French Press Brewer", "Home & Kitchen", 42.50, 17.00, 0.9),
    ("SKU-203", "Bamboo Cutting Board", "Home & Kitchen", 31.00, 11.20, 0.85),
    ("SKU-301", "Organic Coffee Beans 1kg", "Grocery", 22.99, 12.10, 1.8),
    ("SKU-302", "Matcha Latte Tin", "Grocery", 18.50, 7.80, 1.15),
    ("SKU-401", "Merino Crew Socks", "Apparel", 16.00, 5.40, 1.25),
    ("SKU-402", "Everyday Canvas Tote", "Apparel", 28.00, 9.60, 0.95),
]

STORE_FACTORS = {
    "STR-001": 1.30,
    "STR-002": 1.05,
    "STR-003": 0.92,
    "STR-004": 1.15,
    "STR-005": 0.88,
}

# Planted anomalies: (date, store_id, product_id, multiplier)
ANOMALIES = {
    (date(2025, 3, 14), "STR-001", "SKU-101"): 3.8,   # Viral promo spike
    (date(2025, 6, 22), "STR-004", "SKU-301"): 3.2,   # Heatwave / local event spike
    (date(2025, 9, 8), "STR-002", "SKU-102"): 0.12,   # Supply disruption drop
    (date(2025, 11, 28), "STR-001", "SKU-101"): 4.2,  # Black Friday surge
    (date(2025, 11, 28), "STR-004", "SKU-103"): 3.9,  # Black Friday surge
    (date(2025, 10, 15), "STR-003", "SKU-201"): 0.15, # Stockout dip
}


def generate_rows(
    start_date: date = START_DATE,
    end_date: date = END_DATE,
    seed: int = SEED,
    inject_quality_issues: bool = True,
) -> list[dict[str, object]]:
    rng = random.Random(seed)
    rows: list[dict[str, object]] = []
    total_days = (end_date - start_date).days + 1

    # Aggregate at daily store-category level + key SKU rows to keep CSV fast & realistic (~9k rows)
    for day_idx in range(total_days):
        current = start_date + timedelta(days=day_idx)
        dow = current.weekday()  # 0=Mon .. 6=Sun
        month = current.month

        # Growth trend (+18% across 2 years)
        trend = 1.0 + 0.18 * (day_idx / max(total_days - 1, 1))
        # Weekly seasonality: Fri-Sun stronger
        weekly = [0.86, 0.88, 0.94, 0.98, 1.15, 1.28, 1.12][dow]
        # Annual seasonality: Q4 peak, Jan/Feb trough
        annual = 1.0 + 0.22 * math.sin((2 * math.pi * (month - 3.5)) / 12.0)
        if month == 11 and current.day >= 20:
            annual += 0.28
        elif month == 12 and current.day <= 24:
            annual += 0.35

        # Sample 12 store-product pairs per day (or deterministic rotation covering all pairs every 4 days)
        for store_id, store_name, region in STORES:
            s_factor = STORE_FACTORS[store_id]
            # 3 products sampled per store per day ensures dense series while keeping ~10.9k rows
            for sku_offset in range(3):
                store_num = int(store_id.split("-")[1])
                product_idx = (day_idx * 3 + sku_offset + store_num * 2) % len(PRODUCTS)
                sku, pname, category, price, cost, p_factor = PRODUCTS[product_idx]

                is_promo = (current.day in (1, 15)) or (month == 11 and current.day >= 25)
                promo_lift = 1.25 if is_promo else 1.0
                discount = round(price * (0.12 if is_promo else rng.choice([0.0, 0.0, 0.0, 0.05])), 2)

                anomaly_mult = ANOMALIES.get((current, store_id, sku), 1.0)
                base_qty = 14.0 * s_factor * p_factor * trend * weekly * annual * promo_lift
                noise = rng.gauss(1.0, 0.14)
                qty = max(1, int(round(base_qty * max(0.35, noise) * anomaly_mult)))

                effective_price = round(price - discount, 2)
                revenue = round(qty * effective_price, 2)
                total_cost = round(qty * cost, 2)

                rows.append(
                    {
                        "order_date": current.isoformat(),
                        "store_id": store_id,
                        "store_name": store_name,
                        "region": region,
                        "product_id": sku,
                        "product_name": pname,
                        "category": category,
                        "quantity": qty,
                        "unit_price": price,
                        "discount": discount,
                        "revenue": revenue,
                        "cost": total_cost,
                        "is_promotion": 1 if is_promo else 0,
                    }
                )

    if inject_quality_issues and len(rows) > 100:
        # Inject ~0.4% missing values in non-date numeric/string columns to exercise quality checks
        for idx in rng.sample(range(len(rows)), k=max(10, int(len(rows) * 0.004))):
            field = rng.choice(["cost", "discount", "region"])
            rows[idx][field] = ""
        # Inject 18 exact duplicate rows
        for idx in rng.sample(range(len(rows)), k=18):
            rows.append(dict(rows[idx]))

    return rows


def main() -> None:
    out_dir = Path(__file__).resolve().parent
    out_path = out_dir / "retail_sales_demo.csv"
    rows = generate_rows()
    fieldnames = list(rows[0].keys())
    with out_path.open("w", newline="", encoding="utf-8") as fp:
        writer = csv.DictWriter(fp, fieldnames=fieldnames)
        writer.writeheader()
        writer.writerows(rows)
    print(f"Generated {len(rows)} rows at {out_path}")


if __name__ == "__main__":
    main()
