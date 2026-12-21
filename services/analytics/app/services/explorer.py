from __future__ import annotations

import math
from pathlib import Path
from typing import Any

import numpy as np
import pandas as pd

from app.schemas.contracts import (
    ExploreRequest,
    ExploreResponse,
    ExploreStats,
    HistogramBin,
)
from app.services.profiling import build_column_profile, load_dataframe


def _sanitize_value(value: Any) -> Any:
    if value is None:
        return None
    if isinstance(value, (float, np.floating)):
        if math.isnan(float(value)) or math.isinf(float(value)):
            return None
        return round(float(value), 6)
    if isinstance(value, (np.integer,)):
        return int(value)
    if isinstance(value, (np.bool_,)):
        return bool(value)
    if pd.isna(value):
        return None
    return value


def apply_filters_and_search(
    df: pd.DataFrame,
    search: str | None = None,
    filters: dict[str, str] | None = None,
    sort_by: str | None = None,
    sort_dir: str = "asc",
) -> pd.DataFrame:
    filtered = df.copy()

    if filters:
        for col, val in filters.items():
            if col in filtered.columns and val is not None and str(val).strip() != "":
                target = str(val).strip().lower()
                filtered = filtered[filtered[col].astype(str).str.lower() == target]

    if search and search.strip():
        needle = search.strip().lower()
        mask = pd.Series(False, index=filtered.index)
        for col in filtered.columns:
            mask = mask | filtered[col].astype(str).str.lower().str.contains(needle, na=False, regex=False)
        filtered = filtered[mask]

    if sort_by and sort_by in filtered.columns:
        ascending = sort_dir.lower() != "desc"
        filtered = filtered.sort_values(by=sort_by, ascending=ascending, kind="mergesort", na_position="last")

    return filtered


def explore_dataset(path: Path, request: ExploreRequest) -> ExploreResponse:
    df = load_dataframe(path)
    total_rows = int(len(df))
    filtered = apply_filters_and_search(
        df,
        search=request.search,
        filters=request.filters,
        sort_by=request.sort_by,
        sort_dir=request.sort_dir,
    )
    filtered_rows = int(len(filtered))

    start = (request.page - 1) * request.page_size
    end = start + request.page_size
    page_df = filtered.iloc[start:end]

    rows = [
        {col: _sanitize_value(val) for col, val in record.items()}
        for record in page_df.to_dict(orient="records")
    ]

    stats: ExploreStats | None = None
    if request.include_stats:
        profiles = [build_column_profile(filtered, col) for col in filtered.columns]
        numeric_cols = [p.name for p in profiles if p.inferred_type == "numeric"]
        histograms: dict[str, list[HistogramBin]] = {}

        for col in numeric_cols[:8]:
            numeric = pd.to_numeric(filtered[col], errors="coerce").dropna()
            if len(numeric) >= 2 and numeric.nunique() > 1:
                counts, edges = np.histogram(numeric.to_numpy(dtype=float), bins=min(12, max(4, int(numeric.nunique()))))
                histograms[col] = [
                    HistogramBin(
                        bin_start=round(float(edges[i]), 4),
                        bin_end=round(float(edges[i + 1]), 4),
                        count=int(counts[i]),
                    )
                    for i in range(len(counts))
                ]

        correlations: dict[str, dict[str, float | None]] = {}
        if len(numeric_cols) >= 2:
            num_df = filtered[numeric_cols[:10]].apply(pd.to_numeric, errors="coerce")
            corr_matrix = num_df.corr()
            for row_col in corr_matrix.index:
                correlations[str(row_col)] = {}
                for col_name in corr_matrix.columns:
                    raw = corr_matrix.loc[row_col, col_name]
                    correlations[str(row_col)][str(col_name)] = None if pd.isna(raw) else round(float(raw), 4)

        missing_summary = {col: int(filtered[col].isna().sum()) for col in filtered.columns}
        stats = ExploreStats(
            numeric_columns=numeric_cols,
            histograms=histograms,
            correlations=correlations,
            missing_summary=missing_summary,
            column_profiles=profiles,
        )

    return ExploreResponse(
        columns=list(df.columns),
        rows=rows,
        total_rows=total_rows,
        filtered_rows=filtered_rows,
        page=request.page,
        page_size=request.page_size,
        stats=stats,
    )
