using System.Net.Http.Json;
using System.Text.Json;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace DataLens.Infrastructure.Services;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";
    public string RootPath { get; set; } = "./storage";
}

public sealed class LocalFileStorageService(IOptions<StorageOptions> options) : IFileStorageService
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    public string ComputeAbsolutePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey))
            throw new BadRequestAppException("Invalid storage key.");

        Directory.CreateDirectory(_root);
        var full = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new BadRequestAppException("Storage key escapes root directory.");
        return full;
    }

    public async Task<string> SaveStreamAsync(string storageKey, Stream content, CancellationToken cancellationToken = default)
    {
        var fullPath = ComputeAbsolutePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using var fileStream = File.Create(fullPath);
        await content.CopyToAsync(fileStream, cancellationToken);
        return storageKey;
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = ComputeAbsolutePath(storageKey);
        if (!File.Exists(fullPath)) throw new NotFoundException("Stored file not found.");
        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult(stream);
    }

    public Task DeleteIfExistsAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = ComputeAbsolutePath(storageKey);
        if (File.Exists(fullPath)) File.Delete(fullPath);
        return Task.CompletedTask;
    }
}

public sealed class AuditService(IAppDbContext db) : IAuditService
{
    public async Task LogAsync(
        Guid organizationId,
        Guid? userId,
        string? userEmail,
        string action,
        string entityType,
        string entityId,
        object? metadata = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OrganizationId = organizationId,
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            MetadataJson = metadata is null ? "{}" : JsonSerializer.Serialize(metadata),
            IpAddress = ipAddress
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class AnalyticsServiceOptions
{
    public const string SectionName = "AnalyticsService";
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public string ServiceKey { get; set; } = "dev_internal_service_key_change_me";
    public int TimeoutSeconds { get; set; } = 120;
}

public sealed class AnalyticsServiceClient(HttpClient http) : IAnalyticsServiceClient
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var resp = await http.GetAsync("/health", cancellationToken);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public Task<PythonProfileResponse> ProfileDatasetAsync(PythonProfileRequest request, CancellationToken cancellationToken = default) =>
        PostJsonAsync<PythonProfileRequest, PythonProfileResponse>("/internal/v1/datasets/profile", request, cancellationToken);

    public Task<PythonExploreResponse> ExploreDatasetAsync(PythonExploreRequest request, CancellationToken cancellationToken = default) =>
        PostJsonAsync<PythonExploreRequest, PythonExploreResponse>("/internal/v1/datasets/explore", request, cancellationToken);

    public async Task<byte[]> ExportFilteredCsvAsync(PythonExportRequest request, CancellationToken cancellationToken = default)
    {
        var resp = await http.PostAsJsonAsync("/internal/v1/datasets/export-csv", request, JsonOpts, cancellationToken);
        await EnsureSuccessOrThrowAsync(resp, cancellationToken);
        return await resp.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public Task<PythonForecastResponse> RunForecastAsync(PythonForecastRequest request, CancellationToken cancellationToken = default) =>
        PostJsonAsync<PythonForecastRequest, PythonForecastResponse>("/internal/v1/forecasts/run", request, cancellationToken);

    public Task<PythonAnomalyResponse> DetectAnomaliesAsync(PythonAnomalyRequest request, CancellationToken cancellationToken = default) =>
        PostJsonAsync<PythonAnomalyRequest, PythonAnomalyResponse>("/internal/v1/anomalies/detect", request, cancellationToken);

    public Task<PythonReportRenderResponse> RenderReportAsync(PythonReportRenderRequest request, CancellationToken cancellationToken = default) =>
        PostJsonAsync<PythonReportRenderRequest, PythonReportRenderResponse>("/internal/v1/reports/render", request, cancellationToken);

    private async Task<TResp> PostJsonAsync<TReq, TResp>(string path, TReq body, CancellationToken ct)
    {
        var resp = await http.PostAsJsonAsync(path, body, JsonOpts, ct);
        await EnsureSuccessOrThrowAsync(resp, ct);
        var result = await resp.Content.ReadFromJsonAsync<TResp>(JsonOpts, ct);
        return result ?? throw new InvalidOperationException($"Empty response from analytics service endpoint {path}.");
    }

    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;
        var body = await resp.Content.ReadAsStringAsync(ct);
        throw new BadRequestAppException($"Analytics service error ({(int)resp.StatusCode}): {body}");
    }
}
