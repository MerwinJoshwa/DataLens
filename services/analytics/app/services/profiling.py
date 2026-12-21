from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any

import numpy as np
import pandas as pd
from fastapi import HTTPException, status

from app.schemas.contracts import (
    ColumnProfile,
    NormalizedSalesRow,
    ProfileRequest,
    ProfileResponse,
    QualityIssue,
)

# Canonical retail schema synonyms for automatic column detection
RETAIL_SYNONYMS: dict[str, list[str]] = {
    "order_date": ["order_date", "date", "transaction_date", "sale_date", "day", "invoice_date"],
    "store_id": ["store_id", "store_code", "branch_id", "location_id", "store"],
    "store_name": ["store_name", "branch_name", "location_name"],
    "region": ["region", "territory", "market", "area"],
    "product_id": ["product_id", "sku", "item_id", "item_code", "product_code"],
    "product_name": ["product_name", "item_name", "sku_name", "product", "description"],
    "category": ["category", "product_category", "department", "segment"],
    "quantity": ["quantity", "qty", "units", "units_sold", "volume"],
    "unit_price": ["unit_price", "price", "selling_price", "rate"],
    "discount": ["discount", "discount_amount", "promo_discount"],
    "revenue": ["revenue", "sales", "total_sales", "amount", "net_sales", "total_amount"],
    "cost": ["cost", "total_cost", "cogs", "unit_cost"],
    "is_promotion": ["is_promotion", "promo", "promotion", "on_promo"],
}


def _safe_float(value: Any) -> float | None:
    if value is None:
        return None
    try:
        num = float(value)
    except (TypeError, ValueError):
        return None
    if math.isnan(num) or math.isinf(num):
        return None
    return round(num, 6)


def load_dataframe(path: Path, file_format: str | None = None) -> pd.DataFrame:
    fmt = (file_format or path.suffix.lstrip(".")).upper()
    try:
        if fmt == "CSV":
            df = pd.read_csv(path, low_memory=False)
        elif fmt == "JSON":
            raw_text = path.read_text(encoding="utf-8")
            parsed = json.loads(raw_text)
            if isinstance(parsed, dict):
                # Support wrapped payloads such as {"data": [...]} or {"records": [...]}
                for key in ("data", "records", "rows", "items"):
                    if key in parsed and isinstance(parsed[key], list):
                        parsed = parsed[key]
                        break
                else:
                    parsed = [parsed]
            if not isinstance(parsed, list):
                raise ValueError("JSON payload must be an array of objects or wrap a list.")
            df = pd.DataFrame(parsed)
        elif fmt == "XLSX":
            try:
                import openpyxl  # noqa: F401
            except ImportError as exc:
                raise HTTPException(
                    status_code=status.HTTP_501_NOT_IMPLEMENTED,
                    detail="XLSX parsing requires 'openpyxl' to be installed in the analytics service.",
                ) from exc
            df = pd.read_excel(path, engine="openpyxl")
        else:
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail=f"Unsupported file format '{fmt}'. Expected CSV, XLSX, or JSON.",
            )
    except HTTPException:
        raise
    except Exception as exc:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=f"Failed to parse {fmt} file: {exc}",
        ) from exc

    if df.empty or len(df.columns) == 0:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Uploaded dataset contains no rows or columns.",
        )

    df.columns = [str(col).strip() for col in df.columns]
    return df


def infer_column_type(series: pd.Series) -> str:
    non_null = series.dropna()
    if non_null.empty:
        return "text"

    if pd.api.types.is_bool_dtype(non_null):
        return "boolean"
    if pd.api.types.is_numeric_dtype(non_null):
        unique_vals = set(non_null.unique().tolist())
        if unique_vals.issubset({0, 1}) and len(unique_vals) <= 2 and "id" not in str(series.name).lower():
            return "boolean"
        return "numeric"
    if pd.api.types.is_datetime64_any_dtype(non_null):
        return "datetime"

    sample = non_null.astype(str).str.strip()
    if sample.empty:
        return "text"

    # Try datetime parsing on a sample to avoid slow full-column failures on arbitrary text
    probe = sample.head(200)
    parsed_dt = pd.to_datetime(probe, errors="coerce", format="mixed")
    if parsed_dt.notna().mean() >= 0.85:
        return "datetime"

    # Try numeric coercion
    parsed_num = pd.to_numeric(probe.str.replace(",", "", regex=False), errors="coerce")
    if parsed_num.notna().mean() >= 0.9:
        return "numeric"

    nunique = sample.nunique()
    if nunique <= max(30, int(len(sample) * 0.25)):
        return "categorical"
    return "text"


def build_column_profile(df: pd.DataFrame, col: str) -> ColumnProfile:
    series = df[col]
    inferred = infer_column_type(series)
    total = len(df)
    missing = int(series.isna().sum())
    non_null = series.dropna()
    unique_count = int(non_null.nunique()) if not non_null.empty else 0
    sample_values = [
        None if pd.isna(v) else (v.item() if isinstance(v, np.generic) else str(v) if isinstance(v, pd.Timestamp) else v)
        for v in non_null.head(5).tolist()
    ]

    profile = ColumnProfile(
        name=col,
        inferred_type=inferred,  # type: ignore[arg-type]
        missing_count=missing,
        missing_ratio=round(missing / max(total, 1), 6),
        unique_count=unique_count,
        sample_values=sample_values,
    )

    if inferred == "numeric" and not non_null.empty:
        numeric = pd.to_numeric(non_null, errors="coerce").dropna()
        if not numeric.empty:
            q25 = float(numeric.quantile(0.25))
            q75 = float(numeric.quantile(0.75))
            iqr = q75 - q25
            outliers = int(((numeric < (q25 - 1.5 * iqr)) | (numeric > (q75 + 1.5 * iqr))).sum()) if iqr > 0 else 0
            profile.mean = _safe_float(numeric.mean())
            profile.std = _safe_float(numeric.std(ddof=1)) if len(numeric) > 1 else 0.0
            profile.min = _safe_float(numeric.min())
            profile.q25 = _safe_float(q25)
            profile.median = _safe_float(numeric.median())
            profile.q75 = _safe_float(q75)
            profile.max = _safe_float(numeric.max())
            profile.outlier_count = outliers

    return profile


def detect_retail_mapping(columns: list[str], explicit: dict[str, str] | None = None) -> dict[str, str]:
    lower_map = {col.lower().strip(): col for col in columns}
    detected: dict[str, str] = {}

    if explicit:
        for canonical, col_name in explicit.items():
            if col_name in columns:
                detected[canonical] = col_name

    for canonical, candidates in RETAIL_SYNONYMS.items():
        if canonical in detected:
            continue
        for cand in candidates:
            if cand in lower_map:
                detected[canonical] = lower_map[cand]
                break

    return detected


def profile_and_normalize(
    raw_path: Path,
    normalized_path: Path,
    request: ProfileRequest,
    max_sales_rows: int = 50000,
) -> ProfileResponse:
    raw_df = load_dataframe(raw_path, request.file_format)
    raw_row_count = int(len(raw_df))
    duplicate_rows = int(raw_df.duplicated().sum())
    missing_cell_count = int(raw_df.isna().sum().sum())
    total_cells = max(raw_row_count * len(raw_df.columns), 1)
    missing_ratio = round(missing_cell_count / total_cells, 6)

    issues: list[QualityIssue] = []
    if duplicate_rows > 0:
        issues.append(
            QualityIssue(
                severity="warning",
                code="DUPLICATE_ROWS",
                message=f"Detected {duplicate_rows} exact duplicate row(s). {'Dropped during normalization.' if request.drop_duplicates else 'Retained.'}",
            )
        )

    # Profile raw columns before cleaning so users see true source quality
    column_profiles: list[ColumnProfile] = []
    schema_columns: list[dict[str, str]] = []
    for col in raw_df.columns:
        prof = build_column_profile(raw_df, col)
        column_profiles.append(prof)
        schema_columns.append({"name": col, "type": prof.inferred_type})
        if prof.missing_ratio > 0.2:
            issues.append(
                QualityIssue(
                    severity="error",
                    code="HIGH_MISSING_RATE",
                    column=col,
                    message=f"Column '{col}' has {prof.missing_ratio * 100:.1f}% missing values.",
                )
            )
        elif prof.missing_count > 0:
            issues.append(
                QualityIssue(
                    severity="warning",
                    code="MISSING_VALUES",
                    column=col,
                    message=f"Column '{col}' has {prof.missing_count} missing value(s) ({prof.missing_ratio * 100:.2f}%).",
                )
            )
        if prof.outlier_count > 0:
            issues.append(
                QualityIssue(
                    severity="info",
                    code="NUMERIC_OUTLIERS",
                    column=col,
                    message=f"Column '{col}' has {prof.outlier_count} IQR-flagged outlier value(s).",
                )
            )

    # Normalize working copy
    clean_df = raw_df.copy()
    if request.drop_duplicates and duplicate_rows > 0:
        clean_df = clean_df.drop_duplicates().reset_index(drop=True)

    for prof in column_profiles:
        col = prof.name
        if prof.inferred_type == "numeric":
            clean_df[col] = pd.to_numeric(clean_df[col], errors="coerce")
            if request.impute_numeric_strategy == "median" and clean_df[col].notna().any():
                clean_df[col] = clean_df[col].fillna(clean_df[col].median())
            elif request.impute_numeric_strategy == "zero":
                clean_df[col] = clean_df[col].fillna(0)
        elif prof.inferred_type == "datetime":
            parsed = pd.to_datetime(clean_df[col], errors="coerce", format="mixed")
            if parsed.notna().any():
                clean_df[col] = parsed.dt.strftime("%Y-%m-%d")

    normalized_path.parent.mkdir(parents=True, exist_ok=True)
    clean_df.to_csv(normalized_path, index=False, encoding="utf-8")

    # Quality score (0-100): transparent heuristic combining completeness & uniqueness
    dup_penalty = min(20.0, (duplicate_rows / max(raw_row_count, 1)) * 100.0 * 1.5)
    missing_penalty = min(50.0, missing_ratio * 100.0 * 2.5)
    high_missing_cols = sum(1 for p in column_profiles if p.missing_ratio > 0.2)
    col_penalty = min(20.0, high_missing_cols * 5.0)
    quality_score = round(max(0.0, 100.0 - dup_penalty - missing_penalty - col_penalty), 2)

    mapping = detect_retail_mapping(list(clean_df.columns), request.column_mapping)
    is_retail_compatible = "order_date" in mapping and ("revenue" in mapping or ("quantity" in mapping and "unit_price" in mapping))

    sales_rows: list[NormalizedSalesRow] = []
    truncated = False
    if is_retail_compatible and request.include_normalized_sales_rows:
        date_col = mapping["order_date"]
        dates = pd.to_datetime(clean_df[date_col], errors="coerce", format="mixed")
        valid_df = clean_df[dates.notna()].copy()
        valid_df["_norm_date"] = dates[dates.notna()].dt.strftime("%Y-%m-%d")

        if len(valid_df) > max_sales_rows:
            valid_df = valid_df.head(max_sales_rows)
            truncated = True

        def _str_or_none(val: Any) -> str | None:
            if val is None or (isinstance(val, float) and math.isnan(val)):
                return None
            text = str(val).strip()
            return text if text and text.lower() != "nan" else None

        def _num(val: Any, default: float = 0.0) -> float:
            parsed = _safe_float(val)
            return default if parsed is None else parsed

        for row in valid_df.to_dict(orient="records"):
            qty = _num(row.get(mapping["quantity"])) if "quantity" in mapping else 0.0
            unit_price = _num(row.get(mapping["unit_price"])) if "unit_price" in mapping else 0.0
            discount = _num(row.get(mapping["discount"])) if "discount" in mapping else 0.0
            revenue = (
                _num(row.get(mapping["revenue"]))
                if "revenue" in mapping
                else round(qty * max(0.0, unit_price - discount), 2)
            )
            cost_val = _safe_float(row.get(mapping["cost"])) if "cost" in mapping else None
            promo_raw = row.get(mapping["is_promotion"]) if "is_promotion" in mapping else 0
            is_promo = str(promo_raw).strip().lower() in ("1", "true", "yes", "y")

            sales_rows.append(
                NormalizedSalesRow(
                    order_date=str(row["_norm_date"]),
                    store_id=_str_or_none(row.get(mapping["store_id"])) if "store_id" in mapping else None,
                    store_name=_str_or_none(row.get(mapping["store_name"])) if "store_name" in mapping else None,
                    region=_str_or_none(row.get(mapping["region"])) if "region" in mapping else None,
                    product_id=_str_or_none(row.get(mapping["product_id"])) if "product_id" in mapping else None,
                    product_name=_str_or_none(row.get(mapping["product_name"])) if "product_name" in mapping else None,
                    category=_str_or_none(row.get(mapping["category"])) if "category" in mapping else None,
                    quantity=qty,
                    unit_price=unit_price,
                    discount=discount,
                    revenue=revenue,
                    cost=cost_val,
                    is_promotion=is_promo,
                )
            )

    if not issues:
        issues.append(
            QualityIssue(
                severity="info",
                code="CLEAN_DATASET",
                message="No missing values, duplicates, or major outliers detected.",
            )
        )

    return ProfileResponse(
        row_count=int(len(clean_df)),
        raw_row_count=raw_row_count,
        column_count=int(len(clean_df.columns)),
        duplicate_rows=duplicate_rows,
        missing_cell_count=missing_cell_count,
        missing_ratio=missing_ratio,
        quality_score=quality_score,
        schema_columns=schema_columns,
        column_profiles=column_profiles,
        issues=issues,
        detected_retail_mapping=mapping,
        is_retail_compatible=is_retail_compatible,
        normalized_storage_key=request.normalized_storage_key,
        sales_rows=sales_rows,
        sales_rows_truncated=truncated,
    )
