using System.Text.Json;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Services;

public sealed class ForecastService(IAppDbContext db, ITenantContext tenant, IAuditService auditService)
{
    public async Task<(ForecastRunSummaryDto Run, Guid JobId)> CreateForecastAsync(CreateForecastRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Analyst, "run predictive forecasts");

        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == req.DatasetId && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.Status != DatasetStatus.Ready || string.IsNullOrEmpty(ds.NormalizedStorageKey))
        {
            throw new BadRequestAppException("Dataset must be processed and Ready before running a forecast.");
        }

        var modelType = Enum.Parse<ForecastModelType>(req.ModelType, ignoreCase: true);
        var filters = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(req.StoreId)) filters["store_id"] = req.StoreId.Trim();
        if (!string.IsNullOrWhiteSpace(req.Category)) filters["category"] = req.Category.Trim();

        var run = new ForecastRun
        {
            OrganizationId = orgId,
            WorkspaceId = ds.WorkspaceId,
            DatasetId = ds.Id,
            CreatedById = userId,
            DateColumn = req.DateColumn.Trim(),
            TargetMetric = req.TargetMetric.Trim(),
            Granularity = req.Granularity.Trim().ToLowerInvariant(),
            HorizonDays = req.HorizonDays,
            ModelType = modelType,
            ScopeFilterJson = JsonSerializer.Serialize(filters),
            Status = ForecastStatus.Queued
        };

        var job = new DataJob
        {
            OrganizationId = orgId,
            DatasetId = ds.Id,
            RequestedById = userId,
            JobType = DataJobType.Forecast,
            Status = DataJobStatus.Queued,
            PayloadJson = JsonSerializer.Serialize(new { forecastRunId = run.Id, testRatio = req.TestRatio })
        };

        db.ForecastRuns.Add(run);
        db.DataJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "forecast.queued", "ForecastRun", run.Id.ToString(), new { ds.Name, req.ModelType, req.TargetMetric, req.HorizonDays }, ip, ct);

        return (ToSummary(run, ds.Name), job.Id);
    }

    public async Task<IReadOnlyList<ForecastRunSummaryDto>> ListAsync(Guid? datasetId, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var query = db.ForecastRuns.Include(f => f.Dataset).Where(f => f.OrganizationId == orgId);
        if (datasetId.HasValue) query = query.Where(f => f.DatasetId == datasetId.Value);

        var items = await query.OrderByDescending(f => f.CreatedAt).Take(100).ToListAsync(ct);
        return items.Select(f => ToSummary(f, f.Dataset.Name)).ToList();
    }

    public async Task<ForecastRunDetailDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var run = await db.ForecastRuns
            .Include(f => f.Dataset)
            .Include(f => f.Predictions)
            .FirstOrDefaultAsync(f => f.Id == id && f.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Forecast run not found.");

        var preds = run.Predictions
            .OrderBy(p => p.TargetDate)
            .Select(p => new PredictionPointDto(p.TargetDate, p.SegmentKey, p.ActualValue, p.PredictedValue, p.LowerBound, p.UpperBound, p.IsHoldout))
            .ToList();

        return new ForecastRunDetailDto(
            ToSummary(run, run.Dataset.Name),
            run.TrainPoints, run.TestPoints,
            run.ScopeFilterJson, run.MetricsComparisonJson,
            run.FeatureImportanceJson, run.MethodologyNotesJson, preds);
    }

    private static ForecastRunSummaryDto ToSummary(ForecastRun f, string datasetName) =>
        new(f.Id, f.DatasetId, datasetName, f.TargetMetric, f.Granularity, f.HorizonDays,
            f.ModelType.ToString(), f.Mae, f.Rmse, f.Mape, f.Smape, f.BaselineMae,
            f.Status.ToString(), f.ErrorMessage, f.TrainStart, f.TrainEnd, f.TestStart, f.TestEnd, f.CreatedAt);
}

public sealed class AnomalyService(IAppDbContext db, ITenantContext tenant, IAuditService auditService)
{
    public async Task<Guid> QueueDetectionAsync(DetectAnomaliesRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Analyst, "run anomaly detection");

        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == req.DatasetId && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.Status != DatasetStatus.Ready)
        {
            throw new BadRequestAppException("Dataset must be Ready before running anomaly detection.");
        }

        var job = new DataJob
        {
            OrganizationId = orgId,
            DatasetId = ds.Id,
            RequestedById = userId,
            JobType = DataJobType.AnomalyDetection,
            Status = DataJobStatus.Queued,
            PayloadJson = JsonSerializer.Serialize(req)
        };
        db.DataJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "anomaly.detection_queued", "Dataset", ds.Id.ToString(), req, ip, ct);
        return job.Id;
    }

    public async Task<IReadOnlyList<AnomalyEventDto>> ListAsync(Guid? datasetId, string? severity, string? status, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var query = db.AnomalyEvents.Include(a => a.Dataset).Where(a => a.OrganizationId == orgId);
        if (datasetId.HasValue) query = query.Where(a => a.DatasetId == datasetId.Value);
        if (!string.IsNullOrWhiteSpace(severity) && Enum.TryParse<AnomalySeverity>(severity, true, out var sev))
            query = query.Where(a => a.Severity == sev);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AnomalyStatus>(status, true, out var st))
            query = query.Where(a => a.Status == st);

        var items = await query
            .OrderByDescending(a => a.Severity)
            .ThenByDescending(a => a.DetectedDate)
            .Take(200)
            .ToListAsync(ct);

        return items.Select(a => ToDto(a, a.Dataset.Name)).ToList();
    }

    public async Task<AnomalyEventDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var a = await db.AnomalyEvents.Include(x => x.Dataset)
            .FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Anomaly event not found.");
        return ToDto(a, a.Dataset.Name);
    }

    public async Task<AnomalyEventDto> UpdateStatusAsync(Guid id, string status, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Analyst, "update anomaly status");

        if (!Enum.TryParse<AnomalyStatus>(status, true, out var parsed))
        {
            throw new BadRequestAppException("Status must be Open, Acknowledged, or Resolved.");
        }

        var a = await db.AnomalyEvents.Include(x => x.Dataset)
            .FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Anomaly event not found.");

        a.Status = parsed;
        a.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "anomaly.status_updated", "AnomalyEvent", a.Id.ToString(), new { status = parsed.ToString() }, ip, ct);
        return ToDto(a, a.Dataset.Name);
    }

    private static AnomalyEventDto ToDto(AnomalyEvent a, string datasetName) =>
        new(a.Id, a.DatasetId, datasetName, a.DetectedDate, a.Metric, a.SegmentKey,
            a.ObservedValue, a.ExpectedValue, a.DeviationPct, a.Severity.ToString(),
            a.Detector, a.Score, a.Explanation, a.Recommendation, a.Status.ToString(), a.CreatedAt);
}

public sealed class ReportService(
    IAppDbContext db,
    ITenantContext tenant,
    IFileStorageService storage,
    IAuditService auditService)
{
    public async Task<(ReportDto Report, Guid JobId)> CreateReportAsync(CreateReportRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Analyst, "generate reports");

        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == req.DatasetId && d.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Dataset not found.");

        if (ds.Status != DatasetStatus.Ready)
        {
            throw new BadRequestAppException("Dataset must be Ready before generating a report.");
        }

        var reportType = Enum.Parse<ReportType>(req.ReportType, ignoreCase: true);
        var format = Enum.Parse<ReportFormat>(req.Format, ignoreCase: true);

        var report = new Report
        {
            OrganizationId = orgId,
            WorkspaceId = ds.WorkspaceId,
            DatasetId = ds.Id,
            CreatedById = userId,
            Title = req.Title.Trim(),
            ReportType = reportType,
            Format = format,
            ParametersJson = JsonSerializer.Serialize(new { req.From, req.To }),
            Status = DataJobStatus.Queued
        };

        var job = new DataJob
        {
            OrganizationId = orgId,
            DatasetId = ds.Id,
            RequestedById = userId,
            JobType = DataJobType.ReportGeneration,
            Status = DataJobStatus.Queued,
            PayloadJson = JsonSerializer.Serialize(new { reportId = report.Id })
        };

        db.Reports.Add(report);
        db.DataJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "report.requested", "Report", report.Id.ToString(), new { report.Title, format = format.ToString() }, ip, ct);
        return (new ReportDto(report.Id, ds.Id, ds.Name, report.Title, report.ReportType.ToString(), report.Format.ToString(), 0, report.Status.ToString(), null, report.CreatedAt), job.Id);
    }

    public async Task<IReadOnlyList<ReportDto>> ListAsync(CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        return await db.Reports
            .Include(r => r.Dataset)
            .Where(r => r.OrganizationId == orgId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReportDto(r.Id, r.DatasetId, r.Dataset.Name, r.Title, r.ReportType.ToString(), r.Format.ToString(), r.FileSizeBytes, r.Status.ToString(), r.ErrorMessage, r.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<ReportDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var r = await db.Reports.Include(x => x.Dataset).FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Report not found.");
        return new ReportDto(r.Id, r.DatasetId, r.Dataset.Name, r.Title, r.ReportType.ToString(), r.Format.ToString(), r.FileSizeBytes, r.Status.ToString(), r.ErrorMessage, r.CreatedAt);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> DownloadAsync(Guid id, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var r = await db.Reports.FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Report not found.");

        if (r.Status != DataJobStatus.Completed || string.IsNullOrEmpty(r.StorageKey))
        {
            throw new BadRequestAppException("Report file is not ready for download.");
        }

        var stream = await storage.OpenReadAsync(r.StorageKey, ct);
        var ext = r.Format == ReportFormat.PDF ? ".pdf" : ".csv";
        var contentType = r.Format == ReportFormat.PDF ? "application/pdf" : "text/csv";
        var safeTitle = string.Concat(r.Title.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        return (stream, contentType, $"{safeTitle}{ext}");
    }
}
