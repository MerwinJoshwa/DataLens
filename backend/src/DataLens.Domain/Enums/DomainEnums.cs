namespace DataLens.Domain.Enums;

public enum MemberRole
{
    Viewer = 0,
    Analyst = 1,
    Admin = 2,
    Owner = 3
}

public enum MemberStatus
{
    Invited = 0,
    Active = 1,
    Disabled = 2
}

public enum DatasetFileFormat
{
    CSV = 0,
    XLSX = 1,
    JSON = 2
}

public enum DatasetStatus
{
    Pending = 0,
    Processing = 1,
    Ready = 2,
    Failed = 3
}

public enum DataJobType
{
    Ingestion = 0,
    Forecast = 1,
    AnomalyDetection = 2,
    ReportGeneration = 3
}

public enum DataJobStatus
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    Failed = 3
}

public enum ForecastModelType
{
    Baseline = 0,
    RandomForest = 1,
    GradientBoosting = 2
}

public enum ForecastStatus
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    Failed = 3
}

public enum AnomalySeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum AnomalyStatus
{
    Open = 0,
    Acknowledged = 1,
    Resolved = 2
}

public enum ReportFormat
{
    CSV = 0,
    PDF = 1
}

public enum ReportType
{
    ExecutiveSummary = 0,
    RevenueAnalysis = 1,
    ProductPerformance = 2,
    StorePerformance = 3,
    ForecastVsActual = 4,
    InventoryRisk = 5
}
