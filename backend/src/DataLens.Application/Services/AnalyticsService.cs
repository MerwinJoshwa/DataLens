using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Services;

public sealed class AnalyticsService(IAppDbContext db, ITenantContext tenant)
{
    private async Task<Dataset?> ResolveRetailDatasetAsync(Guid orgId, Guid? datasetId, CancellationToken ct)
    {
        if (datasetId.HasValue && datasetId.Value != Guid.Empty)
        {
            return await db.Datasets.FirstOrDefaultAsync(d => d.Id == datasetId.Value && d.OrganizationId == orgId, ct)
                ?? throw new NotFoundException("Dataset not found.");
        }

        return await db.Datasets
            .Where(d => d.OrganizationId == orgId && d.Status == DatasetStatus.Ready && d.IsRetailCompatible)
            .OrderByDescending(d => d.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<AnalyticsOverviewDto> GetOverviewAsync(Guid? datasetId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await ResolveRetailDatasetAsync(orgId, datasetId, ct);
        if (ds is null)
        {
            return new AnalyticsOverviewDto(null, null, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null, null, null, null);
        }

        var query = db.SalesRecords.Where(r => r.OrganizationId == orgId && r.DatasetId == ds.Id);
        if (from.HasValue) query = query.Where(r => r.OrderDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.OrderDate <= to.Value);

        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0)
        {
            return new AnalyticsOverviewDto(ds.Id, ds.Name, ds.IsDemo, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null, null, null, null);
        }

        var totalRevenue = rows.Sum(r => r.Revenue);
        var totalUnits = rows.Sum(r => r.Quantity);
        var totalCost = rows.Sum(r => r.Cost ?? 0m);
        var marginPct = totalRevenue > 0 ? Math.Round(((totalRevenue - totalCost) / totalRevenue) * 100m, 2) : 0m;
        var avgOrder = rows.Count > 0 ? Math.Round(totalRevenue / rows.Count, 2) : 0m;
        var stores = rows.Select(r => r.StoreId).Where(s => !string.IsNullOrEmpty(s)).Distinct().Count();
        var products = rows.Select(r => r.ProductId).Where(p => !string.IsNullOrEmpty(p)).Distinct().Count();

        var minDate = rows.Min(r => r.OrderDate);
        var maxDate = rows.Max(r => r.OrderDate);

        // Trailing 30-day vs previous 30-day revenue growth
        var recentCutoff = maxDate.AddDays(-29);
        var priorCutoff = recentCutoff.AddDays(-30);
        var recentRev = rows.Where(r => r.OrderDate >= recentCutoff).Sum(r => r.Revenue);
        var priorRev = rows.Where(r => r.OrderDate >= priorCutoff && r.OrderDate < recentCutoff).Sum(r => r.Revenue);
        double? growthPct = priorRev > 0 ? Math.Round((double)((recentRev - priorRev) / priorRev) * 100.0, 2) : null;

        var openAnomalies = await db.AnomalyEvents.CountAsync(a => a.OrganizationId == orgId && a.DatasetId == ds.Id && a.Status == AnomalyStatus.Open, ct);
        var criticalAnomalies = await db.AnomalyEvents.CountAsync(a => a.OrganizationId == orgId && a.DatasetId == ds.Id && a.Status == AnomalyStatus.Open && a.Severity == AnomalySeverity.Critical, ct);

        var latestForecast = await db.ForecastRuns
            .Where(f => f.OrganizationId == orgId && f.DatasetId == ds.Id && f.Status == ForecastStatus.Completed)
            .OrderByDescending(f => f.CreatedAt)
            .FirstOrDefaultAsync(ct);

        decimal? forecastNext30 = null;
        if (latestForecast is not null)
        {
            var futureSum = await db.Predictions
                .Where(p => p.OrganizationId == orgId && p.ForecastRunId == latestForecast.Id && !p.IsHoldout)
                .OrderBy(p => p.TargetDate)
                .Take(30)
                .SumAsync(p => p.PredictedValue, ct);
            forecastNext30 = Math.Round((decimal)futureSum, 2);
        }

        return new AnalyticsOverviewDto(
            ds.Id, ds.Name, ds.IsDemo,
            Math.Round(totalRevenue, 2), Math.Round(totalUnits, 2), Math.Round(totalCost, 2),
            marginPct, avgOrder, stores, products,
            openAnomalies, criticalAnomalies, growthPct,
            latestForecast?.Mae, latestForecast?.ModelType.ToString(), forecastNext30,
            minDate.ToString("yyyy-MM-dd"), maxDate.ToString("yyyy-MM-dd"));
    }

    public async Task<IReadOnlyList<TimeSeriesPointDto>> GetSalesSeriesAsync(
        Guid? datasetId,
        string granularity,
        DateOnly? from,
        DateOnly? to,
        string? storeId,
        string? category,
        CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await ResolveRetailDatasetAsync(orgId, datasetId, ct);
        if (ds is null) return [];

        var query = db.SalesRecords.Where(r => r.OrganizationId == orgId && r.DatasetId == ds.Id);
        if (from.HasValue) query = query.Where(r => r.OrderDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.OrderDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(storeId)) query = query.Where(r => r.StoreId == storeId);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(r => r.Category == category);

        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0) return [];

        var gran = (granularity ?? "daily").ToLowerInvariant();
        var grouped = gran switch
        {
            "monthly" => rows.GroupBy(r => new DateOnly(r.OrderDate.Year, r.OrderDate.Month, 1)),
            "weekly" => rows.GroupBy(r => r.OrderDate.AddDays(-(((int)r.OrderDate.DayOfWeek + 6) % 7))),
            _ => rows.GroupBy(r => r.OrderDate)
        };

        return grouped
            .OrderBy(g => g.Key)
            .Select(g => new TimeSeriesPointDto(
                g.Key.ToString("yyyy-MM-dd"),
                Math.Round(g.Sum(x => x.Revenue), 2),
                Math.Round(g.Sum(x => x.Quantity), 2),
                Math.Round(g.Sum(x => x.Cost ?? 0m), 2),
                Math.Round(g.Average(x => x.UnitPrice), 2)))
            .ToList();
    }

    public async Task<IReadOnlyList<ProductPerformanceDto>> GetProductsAsync(Guid? datasetId, DateOnly? from, DateOnly? to, int limit, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await ResolveRetailDatasetAsync(orgId, datasetId, ct);
        if (ds is null) return [];

        var query = db.SalesRecords.Where(r => r.OrganizationId == orgId && r.DatasetId == ds.Id);
        if (from.HasValue) query = query.Where(r => r.OrderDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.OrderDate <= to.Value);

        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0) return [];

        var totalDays = Math.Max(1, rows.Select(r => r.OrderDate).Distinct().Count());
        var avgVelocity = (double)rows.GroupBy(r => r.ProductId ?? r.ProductName ?? "unknown")
            .Average(g => g.Sum(x => x.Quantity) / totalDays);

        return rows
            .GroupBy(r => new { Id = r.ProductId ?? "SKU", Name = r.ProductName ?? r.ProductId ?? "Unknown", Cat = r.Category ?? "General" })
            .Select(g =>
            {
                var rev = g.Sum(x => x.Revenue);
                var qty = g.Sum(x => x.Quantity);
                var cost = g.Sum(x => x.Cost ?? 0m);
                var margin = rev > 0 ? Math.Round(((rev - cost) / rev) * 100m, 2) : 0m;
                var velocity = Math.Round((double)qty / totalDays, 2);
                var risk = velocity >= avgVelocity * 1.35 ? "High Velocity (Reorder Watch)" :
                           velocity <= avgVelocity * 0.65 ? "Slow Mover (Overstock Risk)" : "Balanced";
                return new ProductPerformanceDto(g.Key.Id, g.Key.Name, g.Key.Cat, Math.Round(rev, 2), Math.Round(qty, 2), Math.Round(cost, 2), margin, velocity, risk);
            })
            .OrderByDescending(p => p.Revenue)
            .Take(Math.Clamp(limit, 1, 100))
            .ToList();
    }

    public async Task<AnalyticsTrendsDto> GetTrendsAsync(Guid? datasetId, string? storeId, string? category, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var ds = await ResolveRetailDatasetAsync(orgId, datasetId, ct);
        if (ds is null)
        {
            return new AnalyticsTrendsDto(0, [], [], []);
        }

        var query = db.SalesRecords.Where(r => r.OrganizationId == orgId && r.DatasetId == ds.Id);
        if (!string.IsNullOrWhiteSpace(storeId)) query = query.Where(r => r.StoreId == storeId);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(r => r.Category == category);

        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0) return new AnalyticsTrendsDto(0, [], [], []);

        var totalRev = rows.Sum(r => r.Revenue);
        var maxDate = rows.Max(r => r.OrderDate);
        var recentCutoff = maxDate.AddDays(-29);
        var priorCutoff = recentCutoff.AddDays(-30);
        var recentRev = rows.Where(r => r.OrderDate >= recentCutoff).Sum(r => r.Revenue);
        var priorRev = rows.Where(r => r.OrderDate >= priorCutoff && r.OrderDate < recentCutoff).Sum(r => r.Revenue);
        var growth = priorRev > 0 ? Math.Round((double)((recentRev - priorRev) / priorRev) * 100.0, 2) : 0;

        string[] dayOrder = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
        var dow = rows
            .GroupBy(r => r.OrderDate.DayOfWeek.ToString())
            .Select(g =>
            {
                var perDay = g.GroupBy(x => x.OrderDate).Select(dg => dg.Sum(x => x.Revenue)).ToList();
                return new DayOfWeekMetricDto(g.Key, Math.Round(perDay.Average(), 2), Math.Round(g.Sum(x => x.Revenue), 2));
            })
            .OrderBy(d => Array.IndexOf(dayOrder, d.Day))
            .ToList();

        var categories = rows
            .GroupBy(r => r.Category ?? "Uncategorized")
            .Select(g =>
            {
                var cRev = g.Sum(x => x.Revenue);
                return new CategoryMetricDto(
                    g.Key, Math.Round(cRev, 2), Math.Round(g.Sum(x => x.Quantity), 2),
                    totalRev > 0 ? Math.Round((cRev / totalRev) * 100m, 2) : 0m);
            })
            .OrderByDescending(c => c.Revenue)
            .ToList();

        var stores = rows
            .GroupBy(r => new { Id = r.StoreId ?? "ALL", Name = r.StoreName ?? r.StoreId ?? "All Stores", Region = r.Region ?? "N/A" })
            .Select(g =>
            {
                var sRev = g.Sum(x => x.Revenue);
                return new StorePerformanceDto(
                    g.Key.Id, g.Key.Name, g.Key.Region,
                    Math.Round(sRev, 2), Math.Round(g.Sum(x => x.Quantity), 2),
                    totalRev > 0 ? Math.Round((sRev / totalRev) * 100m, 2) : 0m);
            })
            .OrderByDescending(s => s.Revenue)
            .ToList();

        return new AnalyticsTrendsDto(growth, dow, categories, stores);
    }
}
