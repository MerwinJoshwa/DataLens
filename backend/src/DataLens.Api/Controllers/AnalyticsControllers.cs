using DataLens.Application.Common;
using DataLens.Application.DTOs;
using DataLens.Application.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataLens.Api.Controllers;

[ApiController]
[Route("api/datasets")]
[Authorize]
public sealed class DatasetsController(DatasetService datasetService, IConfiguration config) : ControllerBase
{
    [HttpPost("upload")]
    [RequestSizeLimit(55_000_000)]
    public async Task<ActionResult<ApiResponse<DatasetUploadResponse>>> Upload(
        IFormFile file,
        [FromForm] string? name,
        [FromForm] string? description,
        [FromForm] Guid? workspaceId,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { detail = "A non-empty file is required." });

        var maxBytes = config.GetValue<long>("Upload:MaxFileSizeBytes", 52_428_800);
        await using var stream = file.OpenReadStream();
        var result = await datasetService.UploadAsync(
            name ?? string.Empty,
            description,
            workspaceId,
            file.FileName,
            stream,
            file.Length,
            maxBytes,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return Accepted($"/api/datasets/{result.DatasetId}", new ApiResponse<DatasetUploadResponse>(result));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<DatasetDto>>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<PagedResult<DatasetDto>>(await datasetService.ListAsync(page, pageSize, search, status, ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<DatasetDto>>> GetById(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<DatasetDto>(await datasetService.GetByIdAsync(id, ct)));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await datasetService.DeleteAsync(id, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/quality")]
    public async Task<ActionResult<ApiResponse<DatasetQualityDto>>> Quality(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<DatasetQualityDto>(await datasetService.GetQualityAsync(id, ct)));

    [HttpGet("{id:guid}/preview")]
    public async Task<ActionResult<ApiResponse<PythonExploreResponse>>> Preview(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDir = "asc",
        [FromQuery] string? filterColumn = null,
        [FromQuery] string? filterValue = null,
        [FromQuery] bool includeStats = true,
        CancellationToken ct = default)
    {
        var filters = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(filterColumn) && !string.IsNullOrWhiteSpace(filterValue))
            filters[filterColumn] = filterValue;

        var res = await datasetService.PreviewAsync(id, page, pageSize, search, sortBy, sortDir, filters, includeStats, ct);
        return Ok(new ApiResponse<PythonExploreResponse>(res));
    }

    [HttpGet("{id:guid}/export")]
    public async Task<IActionResult> Export(
        Guid id,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDir = "asc",
        [FromQuery] string? filterColumn = null,
        [FromQuery] string? filterValue = null,
        CancellationToken ct = default)
    {
        var filters = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(filterColumn) && !string.IsNullOrWhiteSpace(filterValue))
            filters[filterColumn] = filterValue;

        var bytes = await datasetService.ExportFilteredAsync(id, search, sortBy, sortDir, filters, ct);
        return File(bytes, "text/csv", $"dataset_{id:N}_filtered.csv");
    }
}

[ApiController]
[Route("api/jobs")]
[Authorize]
public sealed class JobsController(DatasetService datasetService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<DataJobDto>>> GetById(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<DataJobDto>(await datasetService.GetJobAsync(id, ct)));
}

[ApiController]
[Route("api/analytics")]
[Authorize]
public sealed class AnalyticsController(AnalyticsService analyticsService) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<AnalyticsOverviewDto>>> Overview(
        [FromQuery] Guid? datasetId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<AnalyticsOverviewDto>(await analyticsService.GetOverviewAsync(datasetId, from, to, ct)));

    [HttpGet("sales")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TimeSeriesPointDto>>>> Sales(
        [FromQuery] Guid? datasetId = null,
        [FromQuery] string granularity = "daily",
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] string? storeId = null,
        [FromQuery] string? category = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<IReadOnlyList<TimeSeriesPointDto>>(await analyticsService.GetSalesSeriesAsync(datasetId, granularity, from, to, storeId, category, ct)));

    [HttpGet("products")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ProductPerformanceDto>>>> Products(
        [FromQuery] Guid? datasetId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] int limit = 25,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<IReadOnlyList<ProductPerformanceDto>>(await analyticsService.GetProductsAsync(datasetId, from, to, limit, ct)));

    [HttpGet("trends")]
    public async Task<ActionResult<ApiResponse<AnalyticsTrendsDto>>> Trends(
        [FromQuery] Guid? datasetId = null,
        [FromQuery] string? storeId = null,
        [FromQuery] string? category = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<AnalyticsTrendsDto>(await analyticsService.GetTrendsAsync(datasetId, storeId, category, ct)));
}

[ApiController]
[Route("api/forecasts")]
[Authorize]
public sealed class ForecastsController(ForecastService forecastService, IValidator<CreateForecastRequest> validator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> Create([FromBody] CreateForecastRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var (run, jobId) = await forecastService.CreateForecastAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Accepted($"/api/forecasts/{run.Id}", new ApiResponse<object>(new { run, jobId }));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ForecastRunSummaryDto>>>> List([FromQuery] Guid? datasetId = null, CancellationToken ct = default) =>
        Ok(new ApiResponse<IReadOnlyList<ForecastRunSummaryDto>>(await forecastService.ListAsync(datasetId, ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ForecastRunDetailDto>>> GetById(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<ForecastRunDetailDto>(await forecastService.GetByIdAsync(id, ct)));
}

[ApiController]
[Route("api/anomalies")]
[Authorize]
public sealed class AnomaliesController(AnomalyService anomalyService, IValidator<DetectAnomaliesRequest> validator) : ControllerBase
{
    [HttpPost("detect")]
    public async Task<ActionResult<ApiResponse<object>>> Detect([FromBody] DetectAnomaliesRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var jobId = await anomalyService.QueueDetectionAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Accepted($"/api/jobs/{jobId}", new ApiResponse<object>(new { jobId }));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AnomalyEventDto>>>> List(
        [FromQuery] Guid? datasetId = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<IReadOnlyList<AnomalyEventDto>>(await anomalyService.ListAsync(datasetId, severity, status, ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AnomalyEventDto>>> GetById(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<AnomalyEventDto>(await anomalyService.GetByIdAsync(id, ct)));

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<AnomalyEventDto>>> UpdateStatus(Guid id, [FromBody] UpdateAnomalyStatusRequest request, CancellationToken ct) =>
        Ok(new ApiResponse<AnomalyEventDto>(await anomalyService.UpdateStatusAsync(id, request.Status, HttpContext.Connection.RemoteIpAddress?.ToString(), ct)));
}

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController(ReportService reportService, IValidator<CreateReportRequest> validator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> Create([FromBody] CreateReportRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var (report, jobId) = await reportService.CreateReportAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Accepted($"/api/reports/{report.Id}", new ApiResponse<object>(new { report, jobId }));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReportDto>>>> List(CancellationToken ct) =>
        Ok(new ApiResponse<IReadOnlyList<ReportDto>>(await reportService.ListAsync(ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ReportDto>>> GetById(Guid id, CancellationToken ct) =>
        Ok(new ApiResponse<ReportDto>(await reportService.GetByIdAsync(id, ct)));

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var (stream, contentType, fileName) = await reportService.DownloadAsync(id, ct);
        return File(stream, contentType, fileName);
    }
}
