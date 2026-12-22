using System.Text;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Application.Services;
using DataLens.Application.Validation;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using DataLens.Infrastructure.Persistence;
using DataLens.Infrastructure.Security;
using DataLens.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DataLens.Tests;

internal sealed class FakeAnalyticsClient : IAnalyticsServiceClient
{
    public bool ShouldFailProfile { get; set; }
    public Task<bool> IsHealthyAsync(CancellationToken ct = default) => Task.FromResult(true);

    public Task<PythonProfileResponse> ProfileDatasetAsync(PythonProfileRequest request, CancellationToken ct = default)
    {
        if (ShouldFailProfile) throw new BadRequestAppException("Simulated analytics failure");
        return Task.FromResult(new PythonProfileResponse(
            RowCount: 2, RawRowCount: 2, ColumnCount: 4, DuplicateRows: 0, MissingCellCount: 0, MissingRatio: 0,
            QualityScore: 100,
            SchemaColumns: new[] { new { name = "order_date", type = "datetime" } },
            ColumnProfiles: Array.Empty<object>(),
            Issues: Array.Empty<object>(),
            DetectedRetailMapping: new() { ["order_date"] = "order_date", ["revenue"] = "revenue" },
            IsRetailCompatible: true,
            NormalizedStorageKey: request.NormalizedStorageKey,
            SalesRows:
            [
                new("2025-01-01", "S1", "Downtown", "East", "P1", "Earbuds", "Tech", 4, 50, 0, 200, 100, false),
                new("2025-01-02", "S1", "Downtown", "East", "P1", "Earbuds", "Tech", 6, 50, 0, 300, 150, false)
            ]));
    }

    public Task<PythonExploreResponse> ExploreDatasetAsync(PythonExploreRequest r, CancellationToken ct = default) =>
        Task.FromResult(new PythonExploreResponse([], [], 0, 0, r.Page, r.PageSize, null));
    public Task<byte[]> ExportFilteredCsvAsync(PythonExportRequest r, CancellationToken ct = default) =>
        Task.FromResult(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
    public Task<PythonForecastResponse> RunForecastAsync(PythonForecastRequest r, CancellationToken ct = default) =>
        throw new NotImplementedException();
    public Task<PythonAnomalyResponse> DetectAnomaliesAsync(PythonAnomalyRequest r, CancellationToken ct = default) =>
        throw new NotImplementedException();
    public Task<PythonReportRenderResponse> RenderReportAsync(PythonReportRenderRequest r, CancellationToken ct = default) =>
        throw new NotImplementedException();
}

public sealed class DataLensServiceTests
{
    private static (DataLensDbContext Db, TenantContext Tenant, FakeAnalyticsClient Analytics, LocalFileStorageService Storage, string TempDir) BuildFixture()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "datalens-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var tenant = new TenantContext();
        var options = new DbContextOptionsBuilder<DataLensDbContext>()
            .UseInMemoryDatabase("datalens-" + Guid.NewGuid().ToString("N"))
            .Options;
        var db = new DataLensDbContext(options, tenant);
        var storage = new LocalFileStorageService(Options.Create(new StorageOptions { RootPath = tempDir }));
        return (db, tenant, new FakeAnalyticsClient(), storage, tempDir);
    }

    private static JwtTokenService MakeJwt() =>
        new(Options.Create(new JwtOptions { SecretKey = "unit-test-secret-key-at-least-32-chars-long!!" }));

    [Fact]
    public async Task Register_Login_And_Refresh_Rotate_Tokens()
    {
        var (db, tenant, _, _, _) = BuildFixture();
        var auth = new AuthService(db, new BcryptPasswordHasher(), MakeJwt(), new AuditService(db), tenant);

        var reg = await auth.RegisterAsync(new RegisterRequest("Alice Owner", "alice@acme.test", "StrongPass1", "Acme Retail"), "127.0.0.1", default);
        reg.AccessToken.Should().NotBeNullOrWhiteSpace();
        reg.User.Role.Should().Be("Owner");
        reg.Workspaces.Should().ContainSingle();

        var login = await auth.LoginAsync(new LoginRequest("alice@acme.test", "StrongPass1"), "127.0.0.1", default);
        login.RefreshToken.Should().NotBe(reg.RefreshToken);

        var refreshed = await auth.RefreshAsync(login.RefreshToken, default);
        refreshed.RefreshToken.Should().NotBe(login.RefreshToken);

        // Reusing rotated refresh token must fail
        var act = () => auth.RefreshAsync(login.RefreshToken, default);
        await act.Should().ThrowAsync<UnauthorizedAppException>();
    }

    [Fact]
    public async Task CrossTenant_DatasetAccess_IsBlocked()
    {
        var (db, tenant, analytics, storage, tempDir) = BuildFixture();
        try
        {
            var hasher = new BcryptPasswordHasher();
            var audit = new AuditService(db);
            var auth = new AuthService(db, hasher, MakeJwt(), audit, tenant);

            var orgA = await auth.RegisterAsync(new RegisterRequest("Owner A", "a@tenant.test", "StrongPass1", "Tenant A"), null, default);
            var orgB = await auth.RegisterAsync(new RegisterRequest("Owner B", "b@tenant.test", "StrongPass1", "Tenant B"), null, default);

            // Upload dataset in Tenant A
            tenant.SetOverride(orgA.User.ActiveOrganizationId, orgA.User.Id, orgA.User.Email, MemberRole.Owner);
            var dsService = new DatasetService(db, tenant, storage, analytics, audit);
            using var csv = new MemoryStream(Encoding.UTF8.GetBytes("order_date,revenue\n2025-01-01,100\n"));
            var upload = await dsService.UploadAsync("Sales A", null, null, "sales.csv", csv, csv.Length, 10_000_000, null, default);

            // Switch context to Tenant B and try to read Tenant A's dataset
            tenant.SetOverride(orgB.User.ActiveOrganizationId, orgB.User.Id, orgB.User.Email, MemberRole.Owner);
            var list = await dsService.ListAsync(1, 20, null, null, default);
            list.Items.Should().BeEmpty();

            var act = () => dsService.GetByIdAsync(upload.DatasetId, default);
            await act.Should().ThrowAsync<NotFoundException>();
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task Viewer_Cannot_Upload_Dataset()
    {
        var (db, tenant, analytics, storage, tempDir) = BuildFixture();
        try
        {
            var auth = new AuthService(db, new BcryptPasswordHasher(), MakeJwt(), new AuditService(db), tenant);
            var org = await auth.RegisterAsync(new RegisterRequest("Owner", "owner@rbac.test", "StrongPass1", "RBAC Corp"), null, default);

            tenant.SetOverride(org.User.ActiveOrganizationId, Guid.NewGuid(), "viewer@rbac.test", MemberRole.Viewer);
            var dsService = new DatasetService(db, tenant, storage, analytics, new AuditService(db));
            using var csv = new MemoryStream(Encoding.UTF8.GetBytes("order_date,revenue\n2025-01-01,100\n"));

            var act = () => dsService.UploadAsync("Blocked", null, null, "sales.csv", csv, csv.Length, 10_000_000, null, default);
            await act.Should().ThrowAsync<ForbiddenException>();
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task JobProcessor_Marks_Dataset_Ready_And_Handles_Failure()
    {
        var (db, tenant, analytics, storage, tempDir) = BuildFixture();
        try
        {
            var audit = new AuditService(db);
            var auth = new AuthService(db, new BcryptPasswordHasher(), MakeJwt(), audit, tenant);
            var org = await auth.RegisterAsync(new RegisterRequest("Owner", "job@acme.test", "StrongPass1", "Job Corp"), null, default);

            tenant.SetOverride(org.User.ActiveOrganizationId, org.User.Id, org.User.Email, MemberRole.Owner);
            var dsService = new DatasetService(db, tenant, storage, analytics, audit);
            using var csv = new MemoryStream(Encoding.UTF8.GetBytes("order_date,revenue\n2025-01-01,200\n"));
            var upload1 = await dsService.UploadAsync("Good", null, null, "good.csv", csv, csv.Length, 10_000_000, null, default);

            var analyticsSvc = new AnalyticsService(db, tenant);
            var processor = new JobProcessor(db, tenant, analytics, analyticsSvc, NullLogger<JobProcessor>.Instance);
            tenant.ClearOverride();

            (await processor.ProcessNextJobAsync()).Should().BeTrue();
            tenant.SetOverride(org.User.ActiveOrganizationId, org.User.Id, org.User.Email, MemberRole.Owner);
            var overview = await analyticsSvc.GetOverviewAsync(upload1.DatasetId, null, null, default);
            overview.TotalRevenue.Should().Be(500m);
            overview.TotalUnits.Should().Be(10m);

            // Now simulate a failed analytics job
            analytics.ShouldFailProfile = true;
            csv.Position = 0;
            var upload2 = await dsService.UploadAsync("Bad", null, null, "bad.csv", csv, csv.Length, 10_000_000, null, default);
            tenant.ClearOverride();
            (await processor.ProcessNextJobAsync()).Should().BeTrue();

            tenant.SetOverride(org.User.ActiveOrganizationId, org.User.Id, org.User.Email, MemberRole.Owner);
            var badDs = await dsService.GetByIdAsync(upload2.DatasetId, default);
            badDs.Status.Should().Be("Failed");
            badDs.ErrorMessage.Should().Contain("Simulated analytics failure");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Validators_Reject_Weak_Password_And_Invalid_Forecast_Model()
    {
        var regVal = new RegisterRequestValidator();
        regVal.Validate(new RegisterRequest("A", "bad-email", "weak", "")).IsValid.Should().BeFalse();

        var fcVal = new CreateForecastRequestValidator();
        fcVal.Validate(new CreateForecastRequest(Guid.NewGuid(), ModelType: "MagicNet")).IsValid.Should().BeFalse();
        fcVal.Validate(new CreateForecastRequest(Guid.NewGuid(), ModelType: "RandomForest", HorizonDays: 30)).IsValid.Should().BeTrue();
    }
}
