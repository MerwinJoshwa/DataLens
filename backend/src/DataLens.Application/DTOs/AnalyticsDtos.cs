namespace DataLens.Application.DTOs;

public sealed record DatasetDto(
    Guid Id,
    Guid WorkspaceId,
    string WorkspaceName,
    string Name,
    string? Description,
    string OriginalFileName,
    string FileFormat,
    long FileSizeBytes,
    int RowCount,
    int ColumnCount,
    bool IsRetailCompatible,
    string Status,
    string? ErrorMessage,
    bool IsDemo,
    double? QualityScore,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DatasetUploadResponse(
    Guid DatasetId,
    Guid JobId,
    string Status,
    string Name,
    string OriginalFileName);

public sealed record DatasetQualityDto(
    Guid DatasetId,
    int RawRowCount,
    int TotalRows,
    int DuplicateRows,
    int MissingCellCount,
    double MissingRatio,
    double QualityScore,
    string SchemaJson,
    string RetailMappingJson,
    string ColumnProfilesJson,
    string IssuesJson,
    DateTimeOffset EvaluatedAt);

public sealed record DataJobDto(
    Guid Id,
    Guid? DatasetId,
    string JobType,
    string Status,
    string? ResultSummaryJson,
    string? ErrorMessage,
    int AttemptCount,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);

public sealed record AnalyticsOverviewDto(
    Guid? DatasetId,
    string? DatasetName,
    bool IsDemo,
    decimal TotalRevenue,
    decimal TotalUnits,
    decimal TotalCost,
    decimal GrossMarginPct,
    decimal AvgOrderValue,
    int ActiveStores,
    int ActiveProducts,
    int OpenAnomalies,
    int CriticalAnomalies,
    double? RevenueGrowthPct,
    double? LatestForecastMae,
    string? LatestForecastModel,
    decimal? ForecastedNext30dRevenue,
    string? DateRangeStart,
    string? DateRangeEnd);

public sealed record TimeSeriesPointDto(
    string Date,
    decimal Revenue,
    decimal Quantity,
    decimal Cost,
    decimal AvgPrice);

public sealed record ProductPerformanceDto(
    string ProductId,
    string ProductName,
    string Category,
    decimal Revenue,
    decimal Quantity,
    decimal Cost,
    decimal MarginPct,
    double DailyVelocity,
    string InventoryRisk);

public sealed record StorePerformanceDto(
    string StoreId,
    string StoreName,
    string Region,
    decimal Revenue,
    decimal Quantity,
    decimal RevenueSharePct);

public sealed record AnalyticsTrendsDto(
    double PeriodOverPeriodGrowthPct,
    IReadOnlyList<DayOfWeekMetricDto> DayOfWeekSeasonality,
    IReadOnlyList<CategoryMetricDto> CategoryBreakdown,
    IReadOnlyList<StorePerformanceDto> StoreComparison);

public sealed record DayOfWeekMetricDto(string Day, decimal AvgRevenue, decimal TotalRevenue);
public sealed record CategoryMetricDto(string Category, decimal Revenue, decimal Quantity, decimal SharePct);

public sealed record CreateForecastRequest(
    Guid DatasetId,
    string DateColumn = "order_date",
    string TargetMetric = "revenue",
    string ModelType = "GradientBoosting",
    string Granularity = "daily",
    int HorizonDays = 30,
    double TestRatio = 0.2,
    string? StoreId = null,
    string? Category = null);

public sealed record ForecastRunSummaryDto(
    Guid Id,
    Guid DatasetId,
    string DatasetName,
    string TargetMetric,
    string Granularity,
    int HorizonDays,
    string ModelType,
    double Mae,
    double Rmse,
    double? Mape,
    double Smape,
    double BaselineMae,
    string Status,
    string? ErrorMessage,
    DateOnly? TrainStart,
    DateOnly? TrainEnd,
    DateOnly? TestStart,
    DateOnly? TestEnd,
    DateTimeOffset CreatedAt);

public sealed record PredictionPointDto(
    DateOnly TargetDate,
    string SegmentKey,
    double? ActualValue,
    double PredictedValue,
    double LowerBound,
    double UpperBound,
    bool IsHoldout);

public sealed record ForecastRunDetailDto(
    ForecastRunSummaryDto Summary,
    int TrainPoints,
    int TestPoints,
    string ScopeFilterJson,
    string MetricsComparisonJson,
    string FeatureImportanceJson,
    string MethodologyNotesJson,
    IReadOnlyList<PredictionPointDto> Predictions);

public sealed record DetectAnomaliesRequest(
    Guid DatasetId,
    string DateColumn = "order_date",
    string Metric = "revenue",
    string Detector = "IsolationForest",
    double Contamination = 0.03,
    double ZScoreThreshold = 2.8,
    string? GroupBy = "store_id");

public sealed record AnomalyEventDto(
    Guid Id,
    Guid DatasetId,
    string DatasetName,
    DateOnly DetectedDate,
    string Metric,
    string SegmentKey,
    double ObservedValue,
    double ExpectedValue,
    double DeviationPct,
    string Severity,
    string Detector,
    double Score,
    string Explanation,
    string Recommendation,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record UpdateAnomalyStatusRequest(string Status);

public sealed record CreateReportRequest(
    Guid DatasetId,
    string Title,
    string ReportType = "ExecutiveSummary",
    string Format = "PDF",
    string? From = null,
    string? To = null);

public sealed record ReportDto(
    Guid Id,
    Guid DatasetId,
    string DatasetName,
    string Title,
    string ReportType,
    string Format,
    long FileSizeBytes,
    string Status,
    string? ErrorMessage,
    DateTimeOffset CreatedAt);
