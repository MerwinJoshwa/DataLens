using DataLens.Application.DTOs;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Interfaces;

public interface ITenantContext
{
    Guid? UserId { get; }
    string? UserEmail { get; }
    Guid? OrganizationId { get; }
    MemberRole? Role { get; }
    bool IsAuthenticated { get; }
    void SetOverride(Guid organizationId, Guid? userId = null, string? userEmail = null, MemberRole? role = null);
    void ClearOverride();
}

public interface IAppDbContext
{
    DbSet<Organization> Organizations { get; }
    DbSet<User> Users { get; }
    DbSet<OrganizationMember> OrganizationMembers { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<Dataset> Datasets { get; }
    DbSet<SalesRecord> SalesRecords { get; }
    DbSet<DataJob> DataJobs { get; }
    DbSet<DataQualityResult> DataQualityResults { get; }
    DbSet<ForecastRun> ForecastRuns { get; }
    DbSet<Prediction> Predictions { get; }
    DbSet<AnomalyEvent> AnomalyEvents { get; }
    DbSet<Report> Reports { get; }
    DbSet<AuditLog> AuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenService
{
    (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user, Organization org, MemberRole role);
    (string PlainToken, string TokenHash, DateTimeOffset ExpiresAt) CreateRefreshToken();
    string HashRefreshToken(string plainToken);
}

public interface IFileStorageService
{
    Task<string> SaveStreamAsync(string storageKey, Stream content, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
    Task DeleteIfExistsAsync(string storageKey, CancellationToken cancellationToken = default);
    string ComputeAbsolutePath(string storageKey);
}

public interface IAuditService
{
    Task LogAsync(
        Guid organizationId,
        Guid? userId,
        string? userEmail,
        string action,
        string entityType,
        string entityId,
        object? metadata = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);
}

public interface IAnalyticsServiceClient
{
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default);
    Task<PythonProfileResponse> ProfileDatasetAsync(PythonProfileRequest request, CancellationToken cancellationToken = default);
    Task<PythonExploreResponse> ExploreDatasetAsync(PythonExploreRequest request, CancellationToken cancellationToken = default);
    Task<byte[]> ExportFilteredCsvAsync(PythonExportRequest request, CancellationToken cancellationToken = default);
    Task<PythonForecastResponse> RunForecastAsync(PythonForecastRequest request, CancellationToken cancellationToken = default);
    Task<PythonAnomalyResponse> DetectAnomaliesAsync(PythonAnomalyRequest request, CancellationToken cancellationToken = default);
    Task<PythonReportRenderResponse> RenderReportAsync(PythonReportRenderRequest request, CancellationToken cancellationToken = default);
}

public interface IJobProcessor
{
    Task<bool> ProcessNextJobAsync(CancellationToken cancellationToken = default);
    Task ProcessJobByIdAsync(Guid jobId, CancellationToken cancellationToken = default);
}
