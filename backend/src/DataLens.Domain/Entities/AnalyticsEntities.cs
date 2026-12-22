using DataLens.Domain.Common;
using DataLens.Domain.Enums;

namespace DataLens.Domain.Entities;

public class ForecastRun : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid DatasetId { get; set; }
    public Dataset Dataset { get; set; } = null!;

    public Guid CreatedById { get; set; }
    public string DateColumn { get; set; } = "order_date";
    public string TargetMetric { get; set; } = "revenue";
    public string Granularity { get; set; } = "daily";
    public int HorizonDays { get; set; } = 30;
    public ForecastModelType ModelType { get; set; } = ForecastModelType.GradientBoosting;
    public string ScopeFilterJson { get; set; } = "{}";

    public DateOnly? TrainStart { get; set; }
    public DateOnly? TrainEnd { get; set; }
    public DateOnly? TestStart { get; set; }
    public DateOnly? TestEnd { get; set; }
    public int TrainPoints { get; set; }
    public int TestPoints { get; set; }

    public double Mae { get; set; }
    public double Rmse { get; set; }
    public double? Mape { get; set; }
    public double Smape { get; set; }
    public double BaselineMae { get; set; }

    public string MetricsComparisonJson { get; set; } = "[]";
    public string FeatureImportanceJson { get; set; } = "[]";
    public string MethodologyNotesJson { get; set; } = "[]";
    public ForecastStatus Status { get; set; } = ForecastStatus.Queued;
    public string? ErrorMessage { get; set; }

    public ICollection<Prediction> Predictions { get; set; } = new List<Prediction>();
}

public class Prediction : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid ForecastRunId { get; set; }
    public ForecastRun ForecastRun { get; set; } = null!;

    public DateOnly TargetDate { get; set; }
    public string SegmentKey { get; set; } = "all";
    public double? ActualValue { get; set; }
    public double PredictedValue { get; set; }
    public double LowerBound { get; set; }
    public double UpperBound { get; set; }
    public bool IsHoldout { get; set; }
}

public class AnomalyEvent : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid DatasetId { get; set; }
    public Dataset Dataset { get; set; } = null!;

    public Guid? ForecastRunId { get; set; }
    public DateOnly DetectedDate { get; set; }
    public string Metric { get; set; } = "revenue";
    public string SegmentKey { get; set; } = "all";
    public double ObservedValue { get; set; }
    public double ExpectedValue { get; set; }
    public double DeviationPct { get; set; }
    public AnomalySeverity Severity { get; set; } = AnomalySeverity.Low;
    public string Detector { get; set; } = "IsolationForest";
    public double Score { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public AnomalyStatus Status { get; set; } = AnomalyStatus.Open;
}

public class Report : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid DatasetId { get; set; }
    public Dataset Dataset { get; set; } = null!;

    public Guid CreatedById { get; set; }
    public string Title { get; set; } = string.Empty;
    public ReportType ReportType { get; set; }
    public ReportFormat Format { get; set; }
    public string ParametersJson { get; set; } = "{}";
    public string? StorageKey { get; set; }
    public long FileSizeBytes { get; set; }
    public DataJobStatus Status { get; set; } = DataJobStatus.Queued;
    public string? ErrorMessage { get; set; }
}

public class AuditLog : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";
    public string? IpAddress { get; set; }
}
