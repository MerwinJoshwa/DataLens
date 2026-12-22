using System.Security.Cryptography;
using System.Text.Json;
using DataLens.Application.Common;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Services;

public sealed class DatasetService(
    IAppDbContext db,
    ITenantContext tenant,
    IFileStorageService storage,
    IAnalyticsServiceClient analyticsClient,
    IAuditService auditService)
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase) { ".csv", ".xlsx", ".json" };

    public async Task<DatasetUploadResponse> UploadAsync(
        string name,
        string? description,
        Guid? workspaceId,
        string originalFileName,
        Stream content,
        long fileSizeBytes,
        long maxFileSizeBytes,
        string? ip,
        CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Analyst, "upload datasets");

        if (fileSizeBytes <= 0)
        {
            throw new BadRequestAppException("Uploaded file is empty.");
        }
        if (fileSizeBytes > maxFileSizeBytes)
        {
            throw new BadRequestAppException($"File exceeds the maximum allowed size of {maxFileSizeBytes / (1024 * 1024)} MB.");
        }

        var safeName = Path.GetFileName(originalFileName);
        var ext = Path.GetExtension(safeName);
        if (!AllowedExtensions.Contains(ext))
        {
            throw new BadRequestAppException("Unsupported file format. Only CSV, XLSX, and JSON files are accepted.");
        }

        var format = ext.ToUpperInvariant() switch
        {
            ".XLSX" => DatasetFileFormat.XLSX,
            ".JSON" => DatasetFileFormat.JSON,
            _ => DatasetFileFormat.CSV
        };

        Workspace workspace;
        if (workspaceId.HasValue && workspaceId.Value != Guid.Empty)
        {
            workspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == workspaceId.Value && w.OrganizationId == orgId, ct)
                ?? throw new NotFoundException("Selected workspace does not exist in this organization.");
        }
        else
        {
            workspace = await db.Workspaces
                .Where(w => w.OrganizationId == orgId)
                .OrderByDescending(w => w.IsDefault)
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("No workspace found for this organization.");
        }

        // Buffer once to compute SHA-256 checksum cleanly and validate non-empty content
        using var mem = new MemoryStream();
        await content.CopyToAsync(mem, ct);
        mem.Position = 0;
        var hashBytes = await SHA256.HashDataAsync(mem, ct);
        var sha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
        mem.Position = 0;

        var datasetId = Guid.NewGuid();
        var rawStorageKey = $"{orgId:N}/{datasetId:N}/raw{ext.ToLowerInvariant()}";
        await storage.SaveStreamAsync(rawStorageKey, mem, ct);

        var dataset = new Dataset
        {
            Id = datasetId,
            OrganizationId = orgId,
            WorkspaceId = workspace.Id,
            UploadedById = userId,
            Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(safeName) : name.Trim(),
            Description = description?.Trim(),
            OriginalFileName = safeName,
            FileFormat = format,
            FileSizeBytes = mem.Length,
            Sha256Hash = sha256,
            RawStorageKey = rawStorageKey,
            Status = DatasetStatus.Pending,
            IsDemo = false
        };

        var job = new DataJob
        {
            OrganizationId = orgId,
            DatasetId = dataset.Id,
            RequestedById = userId,
            JobType = DataJobType.Ingestion,
            Status = DataJobStatus.Queued,
            PayloadJson = JsonSerializer.Serialize(new { datasetId = dataset.Id })
        };

        db.Datasets.Add(dataset);
        db.DataJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "dataset.uploaded", "Dataset", dataset.Id.ToString(), new { dataset.Name, safeName, mem.Length, sha256 }, ip, ct);

        return new DatasetUploadResponse(dataset.Id, job.Id, dataset.Status.ToString(), dataset.Name, dataset.OriginalFileName);
    }

    public async Task<PagedResult<DatasetDto>> ListAsync(int page, int pageSize, string? search, string? status, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Datasets
            .Include(d => d.Workspace)
            .Include(d => d.QualityResult)
            .Where(d => d.OrganizationId == orgId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d => d.Name.ToLower().Contains(term) || d.OriginalFileName.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DatasetStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(d => d.Status == parsedStatus);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DatasetDto(
                d.Id, d.WorkspaceId, d.Workspace.Name, d.Name, d.Description,
                d.OriginalFileName, d.FileFormat.ToString(), d.FileSizeBytes,
                d.RowCount, d.ColumnCount, d.IsRetailCompatible,
                d.Status.ToString(), d.ErrorMessage, d.IsDemo,
                d.QualityResult != null ? d.QualityResult.QualityScore : null,
                d.CreatedAt, d.UpdatedAt))
            .ToListAsync(ct);

        return new PagedResult<DatasetDto>(items, total, page, pageSize);
    }

    public async Task<DatasetDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var d = await db.Datasets
            .Include(x => x.Workspace)
            .Include(x => x.QualityResult)
            .FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        return new DatasetDto(
            d.Id, d.WorkspaceId, d.Workspace.Name, d.Name, d.Description,
            d.OriginalFileName, d.FileFormat.ToString(), d.FileSizeBytes,
            d.RowCount, d.ColumnCount, d.IsRetailCompatible,
            d.Status.ToString(), d.ErrorMessage, d.IsDemo,
            d.QualityResult?.QualityScore, d.CreatedAt, d.UpdatedAt);
    }

    public async Task DeleteAsync(Guid id, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "delete datasets");

        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        await storage.DeleteIfExistsAsync(ds.RawStorageKey, ct);
        if (!string.IsNullOrEmpty(ds.NormalizedStorageKey))
        {
            await storage.DeleteIfExistsAsync(ds.NormalizedStorageKey, ct);
        }

        db.Datasets.Remove(ds);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "dataset.deleted", "Dataset", id.ToString(), new { ds.Name }, ip, ct);
    }

    public async Task<DatasetQualityDto> GetQualityAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await db.Datasets
            .Include(d => d.QualityResult)
            .FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.QualityResult is null)
        {
            throw new BadRequestAppException("Data quality profiling is not yet available for this dataset.");
        }

        var q = ds.QualityResult;
        return new DatasetQualityDto(
            ds.Id, q.RawRowCount, q.TotalRows, q.DuplicateRows, q.MissingCellCount,
            q.MissingRatio, q.QualityScore, ds.SchemaJson, ds.RetailMappingJson,
            q.ColumnProfilesJson, q.IssuesJson, q.EvaluatedAt);
    }

    public async Task<PythonExploreResponse> PreviewAsync(
        Guid id,
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string sortDir,
        Dictionary<string, string>? filters,
        bool includeStats,
        CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.Status != DatasetStatus.Ready || string.IsNullOrEmpty(ds.NormalizedStorageKey))
        {
            throw new BadRequestAppException($"Dataset is currently '{ds.Status}' and not ready to preview.");
        }

        return await analyticsClient.ExploreDatasetAsync(
            new PythonExploreRequest(ds.NormalizedStorageKey, page, pageSize, search, sortBy, sortDir, filters, includeStats),
            ct);
    }

    public async Task<byte[]> ExportFilteredAsync(
        Guid id,
        string? search,
        string? sortBy,
        string sortDir,
        Dictionary<string, string>? filters,
        CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.Status != DatasetStatus.Ready || string.IsNullOrEmpty(ds.NormalizedStorageKey))
        {
            throw new BadRequestAppException("Dataset is not ready for export.");
        }

        return await analyticsClient.ExportFilteredCsvAsync(
            new PythonExportRequest(ds.NormalizedStorageKey, search, sortBy, sortDir, filters),
            ct);
    }

    public async Task<DataJobDto> GetJobAsync(Guid jobId, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var job = await db.DataJobs.FirstOrDefaultAsync(j => j.Id == jobId && j.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Job not found.");

        return new DataJobDto(
            job.Id, job.DatasetId, job.JobType.ToString(), job.Status.ToString(),
            job.ResultSummaryJson, job.ErrorMessage, job.AttemptCount,
            job.StartedAt, job.CompletedAt, job.CreatedAt);
    }
}
