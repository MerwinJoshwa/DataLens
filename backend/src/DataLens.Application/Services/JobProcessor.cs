using System.Text.Json;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataLens.Application.Services;

public sealed class JobProcessor(
    IAppDbContext db,
    ITenantContext tenant,
    IAnalyticsServiceClient analyticsClient,
    AnalyticsService analyticsService,
    ILogger<JobProcessor> logger) : IJobProcessor
{
    public async Task<bool> ProcessNextJobAsync(CancellationToken cancellationToken = default)
    {
        var job = await db.DataJobs
            .IgnoreQueryFilters()
            .Where(j => j.Status == DataJobStatus.Queued)
            .OrderBy(j => j.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (job is null) return false;
        await ExecuteJobAsync(job, cancellationToken);
        return true;
    }

    public async Task ProcessJobByIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.DataJobs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

        if (job is null || job.Status != DataJobStatus.Queued) return;
        await ExecuteJobAsync(job, cancellationToken);
    }

    private async Task ExecuteJobAsync(DataJob job, CancellationToken ct)
    {
        job.Status = DataJobStatus.Running;
        job.AttemptCount++;
        job.StartedAt = DateTimeOffset.UtcNow;
        job.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        tenant.SetOverride(job.OrganizationId, job.RequestedById);
        try
        {
            switch (job.JobType)
            {
                case DataJobType.Ingestion:
                    await HandleIngestionAsync(job, ct);
                    break;
                case DataJobType.Forecast:
                    await HandleForecastAsync(job, ct);
                    break;
                case DataJobType.AnomalyDetection:
                    await HandleAnomalyDetectionAsync(job, ct);
                    break;
                case DataJobType.ReportGeneration:
                    await HandleReportAsync(job, ct);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported job type: {job.JobType}");
            }

            job.Status = DataJobStatus.Completed;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Completed job {JobId} ({JobType}) for org {OrgId}", job.Id, job.JobType, job.OrganizationId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Job {JobId} ({JobType}) failed for org {OrgId}", job.Id, job.JobType, job.OrganizationId);
            job.Status = DataJobStatus.Failed;
            job.ErrorMessage = ex.Message;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.UpdatedAt = DateTimeOffset.UtcNow;
            await MarkParentFailedAsync(job, ex.Message, ct);
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            tenant.ClearOverride();
        }
    }

    private async Task HandleIngestionAsync(DataJob job, CancellationToken ct)
    {
        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == job.DatasetId && d.OrganizationId == job.OrganizationId, ct)
            ?? throw new InvalidOperationException("Dataset missing for ingestion job.");

        ds.Status = DatasetStatus.Processing;
        await db.SaveChangesAsync(ct);

        var normKey = $"{ds.OrganizationId:N}/{ds.Id:N}/normalized.csv";
        var profile = await analyticsClient.ProfileDatasetAsync(
            new PythonProfileRequest(ds.RawStorageKey, ds.FileFormat.ToString(), normKey),
            ct);

        ds.NormalizedStorageKey = profile.NormalizedStorageKey;
        ds.RowCount = profile.RowCount;
        ds.ColumnCount = profile.ColumnCount;
        ds.SchemaJson = JsonSerializer.Serialize(profile.SchemaColumns);
        ds.RetailMappingJson = JsonSerializer.Serialize(profile.DetectedRetailMapping);
        ds.IsRetailCompatible = profile.IsRetailCompatible;
        ds.Status = DatasetStatus.Ready;
        ds.ErrorMessage = null;
        ds.UpdatedAt = DateTimeOffset.UtcNow;

        var existingQuality = await db.DataQualityResults.FirstOrDefaultAsync(q => q.DatasetId == ds.Id, ct);
        if (existingQuality is not null) db.DataQualityResults.Remove(existingQuality);

        db.DataQualityResults.Add(new DataQualityResult
        {
            OrganizationId = ds.OrganizationId,
            DatasetId = ds.Id,
            RawRowCount = profile.RawRowCount,
            TotalRows = profile.RowCount,
            DuplicateRows = profile.DuplicateRows,
            MissingCellCount = profile.MissingCellCount,
            MissingRatio = profile.MissingRatio,
            QualityScore = profile.QualityScore,
            ColumnProfilesJson = JsonSerializer.Serialize(profile.ColumnProfiles),
            IssuesJson = JsonSerializer.Serialize(profile.Issues),
            EvaluatedAt = DateTimeOffset.UtcNow
        });

        // Clear any old sales rows and persist canonical retail fact rows for fast SQL BI
        var oldSales = await db.SalesRecords.Where(s => s.DatasetId == ds.Id).ToListAsync(ct);
        if (oldSales.Count > 0) db.SalesRecords.RemoveRange(oldSales);

        if (profile.IsRetailCompatible && profile.SalesRows.Count > 0)
        {
            var records = profile.SalesRows.Select(r => new SalesRecord
            {
                OrganizationId = ds.OrganizationId,
                DatasetId = ds.Id,
                OrderDate = DateOnly.Parse(r.OrderDate),
                StoreId = r.StoreId,
                StoreName = r.StoreName,
                Region = r.Region,
                ProductId = r.ProductId,
                ProductName = r.ProductName,
                Category = r.Category,
                Quantity = r.Quantity,
                UnitPrice = r.UnitPrice,
                Discount = r.Discount,
                Revenue = r.Revenue,
                Cost = r.Cost,
                IsPromotion = r.IsPromotion
            });
            db.SalesRecords.AddRange(records);
        }

        job.ResultSummaryJson = JsonSerializer.Serialize(new
        {
            rows = profile.RowCount,
            duplicates = profile.DuplicateRows,
            qualityScore = profile.QualityScore,
            isRetailCompatible = profile.IsRetailCompatible
        });
    }

    private async Task HandleForecastAsync(DataJob job, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(job.PayloadJson);
        var runId = doc.RootElement.GetProperty("forecastRunId").GetGuid();
        var testRatio = doc.RootElement.TryGetProperty("testRatio", out var tr) ? tr.GetDouble() : 0.2;

        var run = await db.ForecastRuns.Include(f => f.Dataset)
            .FirstOrDefaultAsync(f => f.Id == runId && f.OrganizationId == job.OrganizationId, ct)
            ?? throw new InvalidOperationException("ForecastRun not found.");

        run.Status = ForecastStatus.Running;
        await db.SaveChangesAsync(ct);

        var filters = JsonSerializer.Deserialize<Dictionary<string, string>>(run.ScopeFilterJson) ?? new();
        var segmentKey = filters.Count > 0 ? string.Join("|", filters.Select(kv => $"{kv.Key}={kv.Value}")) : "all";

        var result = await analyticsClient.RunForecastAsync(
            new PythonForecastRequest(
                run.Dataset.NormalizedStorageKey!,
                run.DateColumn,
                run.TargetMetric,
                run.ModelType.ToString(),
                run.Granularity,
                run.HorizonDays,
                testRatio,
                filters,
                segmentKey),
            ct);

        run.TrainStart = DateOnly.Parse(result.TrainStart);
        run.TrainEnd = DateOnly.Parse(result.TrainEnd);
        run.TestStart = DateOnly.Parse(result.TestStart);
        run.TestEnd = DateOnly.Parse(result.TestEnd);
        run.TrainPoints = result.TrainPoints;
        run.TestPoints = result.TestPoints;
        run.Mae = result.Mae;
        run.Rmse = result.Rmse;
        run.Mape = result.Mape;
        run.Smape = result.Smape;
        run.BaselineMae = result.BaselineMae;
        run.MetricsComparisonJson = JsonSerializer.Serialize(result.MetricsComparison);
        run.FeatureImportanceJson = JsonSerializer.Serialize(result.FeatureImportances);
        run.MethodologyNotesJson = JsonSerializer.Serialize(result.MethodologyNotes);
        run.Status = ForecastStatus.Completed;
        run.UpdatedAt = DateTimeOffset.UtcNow;

        var preds = result.Predictions.Select(p => new Prediction
        {
            OrganizationId = run.OrganizationId,
            ForecastRunId = run.Id,
            TargetDate = DateOnly.Parse(p.TargetDate),
            SegmentKey = p.SegmentKey,
            ActualValue = p.ActualValue,
            PredictedValue = p.PredictedValue,
            LowerBound = p.LowerBound,
            UpperBound = p.UpperBound,
            IsHoldout = p.IsHoldout
        });
        db.Predictions.AddRange(preds);

        job.ResultSummaryJson = JsonSerializer.Serialize(new { forecastRunId = run.Id, result.Mae, result.Rmse, result.Mape });
    }

    private async Task HandleAnomalyDetectionAsync(DataJob job, CancellationToken ct)
    {
        var req = JsonSerializer.Deserialize<DetectAnomaliesRequest>(job.PayloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Invalid anomaly detection payload.");

        var ds = await db.Datasets.FirstOrDefaultAsync(d => d.Id == req.DatasetId && d.OrganizationId == job.OrganizationId, ct)
            ?? throw new InvalidOperationException("Dataset not found.");

        var res = await analyticsClient.DetectAnomaliesAsync(
            new PythonAnomalyRequest(
                ds.NormalizedStorageKey!,
                req.DateColumn,
                req.Metric,
                req.Detector,
                req.Contamination,
                req.ZScoreThreshold,
                req.GroupBy,
                new Dictionary<string, string>()),
            ct);

        // Replace prior open events from the same detector & metric on this dataset to avoid duplicates
        var oldEvents = await db.AnomalyEvents
            .Where(a => a.OrganizationId == ds.OrganizationId && a.DatasetId == ds.Id && a.Detector == res.Detector && a.Metric == res.Metric && a.Status == AnomalyStatus.Open)
            .ToListAsync(ct);
        if (oldEvents.Count > 0) db.AnomalyEvents.RemoveRange(oldEvents);

        var newEvents = res.Events.Select(e => new AnomalyEvent
        {
            OrganizationId = ds.OrganizationId,
            DatasetId = ds.Id,
            DetectedDate = DateOnly.Parse(e.DetectedDate),
            Metric = e.Metric,
            SegmentKey = e.SegmentKey,
            ObservedValue = e.ObservedValue,
            ExpectedValue = e.ExpectedValue,
            DeviationPct = e.DeviationPct,
            Severity = Enum.TryParse<AnomalySeverity>(e.Severity, true, out var sev) ? sev : AnomalySeverity.Low,
            Detector = e.Detector,
            Score = e.Score,
            Explanation = e.Explanation,
            Recommendation = e.Recommendation,
            Status = AnomalyStatus.Open
        });
        db.AnomalyEvents.AddRange(newEvents);

        job.ResultSummaryJson = JsonSerializer.Serialize(new { anomalyCount = res.AnomalyCount, evaluatedPoints = res.EvaluatedPoints });
    }

    private async Task HandleReportAsync(DataJob job, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(job.PayloadJson);
        var reportId = doc.RootElement.GetProperty("reportId").GetGuid();

        var report = await db.Reports.Include(r => r.Dataset)
            .FirstOrDefaultAsync(r => r.Id == reportId && r.OrganizationId == job.OrganizationId, ct)
            ?? throw new InvalidOperationException("Report not found.");

        var org = await db.Organizations.FirstAsync(o => o.Id == report.OrganizationId, ct);
        var creator = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == report.CreatedById, ct);

        report.Status = DataJobStatus.Running;
        await db.SaveChangesAsync(ct);

        var overview = await analyticsService.GetOverviewAsync(report.DatasetId, null, null, ct);
        var products = await analyticsService.GetProductsAsync(report.DatasetId, null, null, 20, ct);
        var trends = await analyticsService.GetTrendsAsync(report.DatasetId, null, null, ct);

        var ext = report.Format == ReportFormat.PDF ? ".pdf" : ".csv";
        var outputKey = $"{report.OrganizationId:N}/reports/{report.Id:N}{ext}";

        var summaryMetrics = new Dictionary<string, object?>
        {
            ["total_revenue"] = $"${overview.TotalRevenue:N2}",
            ["total_units"] = $"{overview.TotalUnits:N0}",
            ["gross_margin_pct"] = $"{overview.GrossMarginPct:N2}%",
            ["active_stores"] = overview.ActiveStores,
            ["active_products"] = overview.ActiveProducts,
            ["open_anomalies"] = overview.OpenAnomalies,
            ["latest_forecast_mae"] = overview.LatestForecastMae?.ToString("N2") ?? "N/A"
        };

        List<string> cols;
        List<Dictionary<string, object?>> tableRows;
        var highlights = new List<string>();

        if (report.ReportType == ReportType.StorePerformance)
        {
            cols = ["store_id", "store_name", "region", "revenue", "quantity", "share_pct"];
            tableRows = trends.StoreComparison.Select(s => new Dictionary<string, object?>
            {
                ["store_id"] = s.StoreId,
                ["store_name"] = s.StoreName,
                ["region"] = s.Region,
                ["revenue"] = s.Revenue,
                ["quantity"] = s.Quantity,
                ["share_pct"] = s.RevenueSharePct
            }).ToList();
            if (trends.StoreComparison.Count > 0)
                highlights.Add($"Top store: {trends.StoreComparison[0].StoreName} contributing {trends.StoreComparison[0].RevenueSharePct:N1}% of revenue.");
        }
        else if (report.ReportType is ReportType.ProductPerformance or ReportType.InventoryRisk)
        {
            cols = ["product_id", "product_name", "category", "revenue", "daily_velocity", "inventory_risk"];
            tableRows = products.Select(p => new Dictionary<string, object?>
            {
                ["product_id"] = p.ProductId,
                ["product_name"] = p.ProductName,
                ["category"] = p.Category,
                ["revenue"] = p.Revenue,
                ["daily_velocity"] = p.DailyVelocity,
                ["inventory_risk"] = p.InventoryRisk
            }).ToList();
            if (products.Count > 0)
                highlights.Add($"Top SKU: {products[0].ProductName} (${products[0].Revenue:N2} revenue, {products[0].MarginPct:N1}% margin).");
        }
        else
        {
            cols = ["category", "revenue", "quantity", "share_pct"];
            tableRows = trends.CategoryBreakdown.Select(c => new Dictionary<string, object?>
            {
                ["category"] = c.Category,
                ["revenue"] = c.Revenue,
                ["quantity"] = c.Quantity,
                ["share_pct"] = c.SharePct
            }).ToList();
            if (overview.RevenueGrowthPct.HasValue)
                highlights.Add($"Recent 30-day revenue growth vs prior period: {overview.RevenueGrowthPct.Value:+0.00;-0.00;0.00}%.");
            if (overview.OpenAnomalies > 0)
                highlights.Add($"There are {overview.OpenAnomalies} open anomaly alert(s) awaiting review ({overview.CriticalAnomalies} critical).");
        }

        var renderRes = await analyticsClient.RenderReportAsync(
            new PythonReportRenderRequest(
                outputKey,
                report.Format.ToString(),
                report.Title,
                org.Name,
                report.Dataset.Name,
                report.ReportType.ToString(),
                creator?.FullName ?? "DataLens",
                summaryMetrics,
                cols,
                tableRows,
                highlights),
            ct);

        report.StorageKey = renderRes.OutputStorageKey;
        report.FileSizeBytes = renderRes.FileSizeBytes;
        report.Status = DataJobStatus.Completed;
        report.UpdatedAt = DateTimeOffset.UtcNow;

        job.ResultSummaryJson = JsonSerializer.Serialize(new { reportId = report.Id, renderRes.FileSizeBytes });
    }

    private async Task MarkParentFailedAsync(DataJob job, string message, CancellationToken ct)
    {
        if (job.JobType == DataJobType.Ingestion && job.DatasetId.HasValue)
        {
            var ds = await db.Datasets.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == job.DatasetId.Value, ct);
            if (ds is not null)
            {
                ds.Status = DatasetStatus.Failed;
                ds.ErrorMessage = message;
            }
        }
        else if (job.JobType == DataJobType.Forecast)
        {
            using var doc = JsonDocument.Parse(job.PayloadJson);
            if (doc.RootElement.TryGetProperty("forecastRunId", out var prop))
            {
                var run = await db.ForecastRuns.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == prop.GetGuid(), ct);
                if (run is not null)
                {
                    run.Status = ForecastStatus.Failed;
                    run.ErrorMessage = message;
                }
            }
        }
        else if (job.JobType == DataJobType.ReportGeneration)
        {
            using var doc = JsonDocument.Parse(job.PayloadJson);
            if (doc.RootElement.TryGetProperty("reportId", out var prop))
            {
                var report = await db.Reports.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == prop.GetGuid(), ct);
                if (report is not null)
                {
                    report.Status = DataJobStatus.Failed;
                    report.ErrorMessage = message;
                }
            }
        }
    }
}
