using System.Text.Json.Serialization;

namespace DataLens.Application.DTOs;

public sealed record PythonProfileRequest(
    [property: JsonPropertyName("storage_key")] string StorageKey,
    [property: JsonPropertyName("file_format")] string FileFormat,
    [property: JsonPropertyName("normalized_storage_key")] string NormalizedStorageKey,
    [property: JsonPropertyName("column_mapping")] Dictionary<string, string>? ColumnMapping = null,
    [property: JsonPropertyName("drop_duplicates")] bool DropDuplicates = true,
    [property: JsonPropertyName("impute_numeric_strategy")] string ImputeNumericStrategy = "median",
    [property: JsonPropertyName("include_normalized_sales_rows")] bool IncludeNormalizedSalesRows = true);

public sealed record PythonSalesRow(
    [property: JsonPropertyName("order_date")] string OrderDate,
    [property: JsonPropertyName("store_id")] string? StoreId,
    [property: JsonPropertyName("store_name")] string? StoreName,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("product_id")] string? ProductId,
    [property: JsonPropertyName("product_name")] string? ProductName,
    [property: JsonPropertyName("category")] string? Category,
    [property: JsonPropertyName("quantity")] decimal Quantity,
    [property: JsonPropertyName("unit_price")] decimal UnitPrice,
    [property: JsonPropertyName("discount")] decimal Discount,
    [property: JsonPropertyName("revenue")] decimal Revenue,
    [property: JsonPropertyName("cost")] decimal? Cost,
    [property: JsonPropertyName("is_promotion")] bool IsPromotion);

public sealed record PythonProfileResponse(
    [property: JsonPropertyName("row_count")] int RowCount,
    [property: JsonPropertyName("raw_row_count")] int RawRowCount,
    [property: JsonPropertyName("column_count")] int ColumnCount,
    [property: JsonPropertyName("duplicate_rows")] int DuplicateRows,
    [property: JsonPropertyName("missing_cell_count")] int MissingCellCount,
    [property: JsonPropertyName("missing_ratio")] double MissingRatio,
    [property: JsonPropertyName("quality_score")] double QualityScore,
    [property: JsonPropertyName("schema_columns")] object SchemaColumns,
    [property: JsonPropertyName("column_profiles")] object ColumnProfiles,
    [property: JsonPropertyName("issues")] object Issues,
    [property: JsonPropertyName("detected_retail_mapping")] Dictionary<string, string> DetectedRetailMapping,
    [property: JsonPropertyName("is_retail_compatible")] bool IsRetailCompatible,
    [property: JsonPropertyName("normalized_storage_key")] string NormalizedStorageKey,
    [property: JsonPropertyName("sales_rows")] List<PythonSalesRow> SalesRows);

public sealed record PythonExploreRequest(
    [property: JsonPropertyName("storage_key")] string StorageKey,
    [property: JsonPropertyName("page")] int Page = 1,
    [property: JsonPropertyName("page_size")] int PageSize = 25,
    [property: JsonPropertyName("search")] string? Search = null,
    [property: JsonPropertyName("sort_by")] string? SortBy = null,
    [property: JsonPropertyName("sort_dir")] string SortDir = "asc",
    [property: JsonPropertyName("filters")] Dictionary<string, string>? Filters = null,
    [property: JsonPropertyName("include_stats")] bool IncludeStats = true);

public sealed record PythonExploreResponse(
    [property: JsonPropertyName("columns")] List<string> Columns,
    [property: JsonPropertyName("rows")] List<Dictionary<string, object?>> Rows,
    [property: JsonPropertyName("total_rows")] int TotalRows,
    [property: JsonPropertyName("filtered_rows")] int FilteredRows,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("page_size")] int PageSize,
    [property: JsonPropertyName("stats")] object? Stats);

public sealed record PythonExportRequest(
    [property: JsonPropertyName("storage_key")] string StorageKey,
    [property: JsonPropertyName("search")] string? Search = null,
    [property: JsonPropertyName("sort_by")] string? SortBy = null,
    [property: JsonPropertyName("sort_dir")] string SortDir = "asc",
    [property: JsonPropertyName("filters")] Dictionary<string, string>? Filters = null);

public sealed record PythonForecastRequest(
    [property: JsonPropertyName("storage_key")] string StorageKey,
    [property: JsonPropertyName("date_column")] string DateColumn,
    [property: JsonPropertyName("target_metric")] string TargetMetric,
    [property: JsonPropertyName("model_type")] string ModelType,
    [property: JsonPropertyName("granularity")] string Granularity,
    [property: JsonPropertyName("horizon_days")] int HorizonDays,
    [property: JsonPropertyName("test_ratio")] double TestRatio,
    [property: JsonPropertyName("filters")] Dictionary<string, string> Filters,
    [property: JsonPropertyName("segment_key")] string SegmentKey);

public sealed record PythonPredictionPoint(
    [property: JsonPropertyName("target_date")] string TargetDate,
    [property: JsonPropertyName("segment_key")] string SegmentKey,
    [property: JsonPropertyName("actual_value")] double? ActualValue,
    [property: JsonPropertyName("predicted_value")] double PredictedValue,
    [property: JsonPropertyName("lower_bound")] double LowerBound,
    [property: JsonPropertyName("upper_bound")] double UpperBound,
    [property: JsonPropertyName("is_holdout")] bool IsHoldout);

public sealed record PythonForecastResponse(
    [property: JsonPropertyName("selected_model")] string SelectedModel,
    [property: JsonPropertyName("target_metric")] string TargetMetric,
    [property: JsonPropertyName("granularity")] string Granularity,
    [property: JsonPropertyName("horizon_days")] int HorizonDays,
    [property: JsonPropertyName("train_start")] string TrainStart,
    [property: JsonPropertyName("train_end")] string TrainEnd,
    [property: JsonPropertyName("test_start")] string TestStart,
    [property: JsonPropertyName("test_end")] string TestEnd,
    [property: JsonPropertyName("train_points")] int TrainPoints,
    [property: JsonPropertyName("test_points")] int TestPoints,
    [property: JsonPropertyName("mae")] double Mae,
    [property: JsonPropertyName("rmse")] double Rmse,
    [property: JsonPropertyName("mape")] double? Mape,
    [property: JsonPropertyName("smape")] double Smape,
    [property: JsonPropertyName("baseline_mae")] double BaselineMae,
    [property: JsonPropertyName("metrics_comparison")] object MetricsComparison,
    [property: JsonPropertyName("feature_importances")] object FeatureImportances,
    [property: JsonPropertyName("predictions")] List<PythonPredictionPoint> Predictions,
    [property: JsonPropertyName("methodology_notes")] object MethodologyNotes);

public sealed record PythonAnomalyRequest(
    [property: JsonPropertyName("storage_key")] string StorageKey,
    [property: JsonPropertyName("date_column")] string DateColumn,
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("detector")] string Detector,
    [property: JsonPropertyName("contamination")] double Contamination,
    [property: JsonPropertyName("zscore_threshold")] double ZScoreThreshold,
    [property: JsonPropertyName("group_by")] string? GroupBy,
    [property: JsonPropertyName("filters")] Dictionary<string, string> Filters);

public sealed record PythonAnomalyEvent(
    [property: JsonPropertyName("detected_date")] string DetectedDate,
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("segment_key")] string SegmentKey,
    [property: JsonPropertyName("observed_value")] double ObservedValue,
    [property: JsonPropertyName("expected_value")] double ExpectedValue,
    [property: JsonPropertyName("deviation_pct")] double DeviationPct,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("detector")] string Detector,
    [property: JsonPropertyName("score")] double Score,
    [property: JsonPropertyName("explanation")] string Explanation,
    [property: JsonPropertyName("recommendation")] string Recommendation);

public sealed record PythonAnomalyResponse(
    [property: JsonPropertyName("detector")] string Detector,
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("evaluated_points")] int EvaluatedPoints,
    [property: JsonPropertyName("anomaly_count")] int AnomalyCount,
    [property: JsonPropertyName("events")] List<PythonAnomalyEvent> Events);

public sealed record PythonReportRenderRequest(
    [property: JsonPropertyName("output_storage_key")] string OutputStorageKey,
    [property: JsonPropertyName("format")] string Format,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("organization_name")] string OrganizationName,
    [property: JsonPropertyName("dataset_name")] string DatasetName,
    [property: JsonPropertyName("report_type")] string ReportType,
    [property: JsonPropertyName("generated_by")] string GeneratedBy,
    [property: JsonPropertyName("summary_metrics")] Dictionary<string, object?> SummaryMetrics,
    [property: JsonPropertyName("table_columns")] List<string> TableColumns,
    [property: JsonPropertyName("table_rows")] List<Dictionary<string, object?>> TableRows,
    [property: JsonPropertyName("highlights")] List<string> Highlights);

public sealed record PythonReportRenderResponse(
    [property: JsonPropertyName("output_storage_key")] string OutputStorageKey,
    [property: JsonPropertyName("file_size_bytes")] long FileSizeBytes,
    [property: JsonPropertyName("format")] string Format);
