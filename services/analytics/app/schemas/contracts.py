from __future__ import annotations

from typing import Any, Literal

from pydantic import BaseModel, Field


class ColumnProfile(BaseModel):
    name: str
    inferred_type: Literal["numeric", "datetime", "boolean", "categorical", "text"]
    missing_count: int
    missing_ratio: float
    unique_count: int
    sample_values: list[Any] = Field(default_factory=list)
    mean: float | None = None
    std: float | None = None
    min: float | None = None
    q25: float | None = None
    median: float | None = None
    q75: float | None = None
    max: float | None = None
    outlier_count: int = 0


class QualityIssue(BaseModel):
    severity: Literal["info", "warning", "error"]
    code: str
    column: str | None = None
    message: str


class ProfileRequest(BaseModel):
    storage_key: str = Field(..., min_length=1)
    file_format: Literal["CSV", "XLSX", "JSON"]
    normalized_storage_key: str = Field(..., min_length=1)
    column_mapping: dict[str, str] | None = None
    drop_duplicates: bool = True
    impute_numeric_strategy: Literal["none", "median", "zero"] = "median"
    include_normalized_sales_rows: bool = True


class NormalizedSalesRow(BaseModel):
    order_date: str
    store_id: str | None = None
    store_name: str | None = None
    region: str | None = None
    product_id: str | None = None
    product_name: str | None = None
    category: str | None = None
    quantity: float = 0.0
    unit_price: float = 0.0
    discount: float = 0.0
    revenue: float = 0.0
    cost: float | None = None
    is_promotion: bool = False


class ProfileResponse(BaseModel):
    row_count: int
    raw_row_count: int
    column_count: int
    duplicate_rows: int
    missing_cell_count: int
    missing_ratio: float
    quality_score: float
    schema_columns: list[dict[str, str]]
    column_profiles: list[ColumnProfile]
    issues: list[QualityIssue]
    detected_retail_mapping: dict[str, str]
    is_retail_compatible: bool
    normalized_storage_key: str
    sales_rows: list[NormalizedSalesRow] = Field(default_factory=list)
    sales_rows_truncated: bool = False


class ExploreRequest(BaseModel):
    storage_key: str = Field(..., min_length=1)
    page: int = Field(default=1, ge=1)
    page_size: int = Field(default=25, ge=1, le=500)
    search: str | None = None
    sort_by: str | None = None
    sort_dir: Literal["asc", "desc"] = "asc"
    filters: dict[str, str] = Field(default_factory=dict)
    include_stats: bool = True


class HistogramBin(BaseModel):
    bin_start: float
    bin_end: float
    count: int


class ExploreStats(BaseModel):
    numeric_columns: list[str]
    histograms: dict[str, list[HistogramBin]]
    correlations: dict[str, dict[str, float | None]]
    missing_summary: dict[str, int]
    column_profiles: list[ColumnProfile]


class ExploreResponse(BaseModel):
    columns: list[str]
    rows: list[dict[str, Any]]
    total_rows: int
    filtered_rows: int
    page: int
    page_size: int
    stats: ExploreStats | None = None


class ExportFilteredRequest(BaseModel):
    storage_key: str = Field(..., min_length=1)
    search: str | None = None
    sort_by: str | None = None
    sort_dir: Literal["asc", "desc"] = "asc"
    filters: dict[str, str] = Field(default_factory=dict)


class ForecastRequest(BaseModel):
    storage_key: str = Field(..., min_length=1)
    date_column: str = "order_date"
    target_metric: str = "revenue"
    model_type: Literal["Baseline", "RandomForest", "GradientBoosting"] = "GradientBoosting"
    granularity: Literal["daily", "weekly"] = "daily"
    horizon_days: int = Field(default=30, ge=1, le=180)
    test_ratio: float = Field(default=0.2, ge=0.1, le=0.4)
    filters: dict[str, str] = Field(default_factory=dict)
    segment_key: str = "all"


class ModelEvaluation(BaseModel):
    model_type: str
    mae: float
    rmse: float
    mape: float | None = None
    mape_excluded_zero_count: int = 0
    smape: float


class PredictionPoint(BaseModel):
    target_date: str
    segment_key: str
    actual_value: float | None = None
    predicted_value: float
    lower_bound: float
    upper_bound: float
    is_holdout: bool


class FeatureImportanceItem(BaseModel):
    feature: str
    importance: float


class ForecastResponse(BaseModel):
    selected_model: str
    target_metric: str
    granularity: str
    horizon_days: int
    train_start: str
    train_end: str
    test_start: str
    test_end: str
    train_points: int
    test_points: int
    mae: float
    rmse: float
    mape: float | None = None
    smape: float
    baseline_mae: float
    metrics_comparison: list[ModelEvaluation]
    feature_importances: list[FeatureImportanceItem]
    predictions: list[PredictionPoint]
    methodology_notes: list[str]


class AnomalyDetectRequest(BaseModel):
    storage_key: str = Field(..., min_length=1)
    date_column: str = "order_date"
    metric: str = "revenue"
    detector: Literal["IsolationForest", "ZScore"] = "IsolationForest"
    contamination: float = Field(default=0.03, ge=0.005, le=0.2)
    zscore_threshold: float = Field(default=2.8, ge=1.5, le=6.0)
    group_by: str | None = None
    filters: dict[str, str] = Field(default_factory=dict)


class AnomalyEventOut(BaseModel):
    detected_date: str
    metric: str
    segment_key: str
    observed_value: float
    expected_value: float
    deviation_pct: float
    severity: Literal["Low", "Medium", "High", "Critical"]
    detector: str
    score: float
    explanation: str
    recommendation: str


class AnomalyDetectResponse(BaseModel):
    detector: str
    metric: str
    evaluated_points: int
    anomaly_count: int
    events: list[AnomalyEventOut]


class ReportRenderRequest(BaseModel):
    output_storage_key: str = Field(..., min_length=1)
    format: Literal["CSV", "PDF"]
    title: str
    organization_name: str
    dataset_name: str
    report_type: str
    generated_by: str
    summary_metrics: dict[str, Any] = Field(default_factory=dict)
    table_columns: list[str] = Field(default_factory=list)
    table_rows: list[dict[str, Any]] = Field(default_factory=list)
    highlights: list[str] = Field(default_factory=list)


class ReportRenderResponse(BaseModel):
    output_storage_key: str
    file_size_bytes: int
    format: str
