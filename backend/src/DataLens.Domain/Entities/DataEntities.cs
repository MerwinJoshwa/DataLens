using DataLens.Domain.Common;
using DataLens.Domain.Enums;

namespace DataLens.Domain.Entities;

public class Dataset : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Guid WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;

    public Guid UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public DatasetFileFormat FileFormat { get; set; }
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string RawStorageKey { get; set; } = string.Empty;
    public string? NormalizedStorageKey { get; set; }
    public int RowCount { get; set; }
    public int ColumnCount { get; set; }
    public string SchemaJson { get; set; } = "[]";
    public string RetailMappingJson { get; set; } = "{}";
    public bool IsRetailCompatible { get; set; }
    public DatasetStatus Status { get; set; } = DatasetStatus.Pending;
    public string? ErrorMessage { get; set; }
    public bool IsDemo { get; set; }

    public DataQualityResult? QualityResult { get; set; }
    public ICollection<DataJob> Jobs { get; set; } = new List<DataJob>();
    public ICollection<SalesRecord> SalesRecords { get; set; } = new List<SalesRecord>();
}

public class SalesRecord : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid DatasetId { get; set; }
    public Dataset Dataset { get; set; } = null!;

    public DateOnly OrderDate { get; set; }
    public string? StoreId { get; set; }
    public string? StoreName { get; set; }
    public string? Region { get; set; }
    public string? ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? Category { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal Revenue { get; set; }
    public decimal? Cost { get; set; }
    public bool IsPromotion { get; set; }
}

public class DataJob : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid? DatasetId { get; set; }
    public Dataset? Dataset { get; set; }

    public Guid RequestedById { get; set; }
    public DataJobType JobType { get; set; }
    public DataJobStatus Status { get; set; } = DataJobStatus.Queued;
    public string PayloadJson { get; set; } = "{}";
    public string? ResultSummaryJson { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public class DataQualityResult : BaseEntity, ITenantOwnedEntity
{
    public Guid OrganizationId { get; set; }
    public Guid DatasetId { get; set; }
    public Dataset Dataset { get; set; } = null!;

    public int RawRowCount { get; set; }
    public int TotalRows { get; set; }
    public int DuplicateRows { get; set; }
    public int MissingCellCount { get; set; }
    public double MissingRatio { get; set; }
    public double QualityScore { get; set; }
    public string ColumnProfilesJson { get; set; } = "[]";
    public string IssuesJson { get; set; } = "[]";
    public DateTimeOffset EvaluatedAt { get; set; } = DateTimeOffset.UtcNow;
}
