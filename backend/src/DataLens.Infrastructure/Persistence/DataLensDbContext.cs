using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Infrastructure.Persistence;

public sealed class DataLensDbContext(
    DbContextOptions<DataLensDbContext> options,
    ITenantContext tenantContext) : DbContext(options), IAppDbContext
{
    private Guid? CurrentOrgId => tenantContext.OrganizationId;

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Dataset> Datasets => Set<Dataset>();
    public DbSet<SalesRecord> SalesRecords => Set<SalesRecord>();
    public DbSet<DataJob> DataJobs => Set<DataJob>();
    public DbSet<DataQualityResult> DataQualityResults => Set<DataQualityResult>();
    public DbSet<ForecastRun> ForecastRuns => Set<ForecastRun>();
    public DbSet<Prediction> Predictions => Set<Prediction>();
    public DbSet<AnomalyEvent> AnomalyEvents => Set<AnomalyEvent>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Organization>(e =>
        {
            e.ToTable("organizations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(140).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Currency).HasMaxLength(8).IsRequired();
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(180).IsRequired();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<OrganizationMember>(e =>
        {
            e.ToTable("organization_members");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.UserId }).IsUnique();
            e.HasOne(x => x.Organization).WithMany(o => o.Members).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany(u => u.Memberships).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Workspace>(e =>
        {
            e.ToTable("workspaces");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
            e.HasOne(x => x.Organization).WithMany(o => o.Workspaces).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<Dataset>(e =>
        {
            e.ToTable("datasets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(140).IsRequired();
            e.Property(x => x.Sha256Hash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            e.HasIndex(x => new { x.OrganizationId, x.Sha256Hash });
            e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Workspace).WithMany(w => w.Datasets).HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<SalesRecord>(e =>
        {
            e.ToTable("sales_records");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.DatasetId, x.OrderDate });
            e.HasIndex(x => new { x.OrganizationId, x.DatasetId, x.Category });
            e.HasIndex(x => new { x.OrganizationId, x.DatasetId, x.StoreId });
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.Discount).HasPrecision(18, 4);
            e.Property(x => x.Revenue).HasPrecision(18, 4);
            e.Property(x => x.Cost).HasPrecision(18, 4);
            e.HasOne(x => x.Dataset).WithMany(d => d.SalesRecords).HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<DataJob>(e =>
        {
            e.ToTable("data_jobs");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            e.HasOne(x => x.Dataset).WithMany(d => d.Jobs).HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<DataQualityResult>(e =>
        {
            e.ToTable("data_quality_results");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DatasetId).IsUnique();
            e.HasOne(x => x.Dataset).WithOne(d => d.QualityResult).HasForeignKey<DataQualityResult>(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<ForecastRun>(e =>
        {
            e.ToTable("forecast_runs");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.DatasetId, x.CreatedAt });
            e.HasOne(x => x.Dataset).WithMany().HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<Prediction>(e =>
        {
            e.ToTable("predictions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.ForecastRunId, x.TargetDate });
            e.HasOne(x => x.ForecastRun).WithMany(f => f.Predictions).HasForeignKey(x => x.ForecastRunId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<AnomalyEvent>(e =>
        {
            e.ToTable("anomaly_events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.DatasetId, x.Severity, x.Status });
            e.HasOne(x => x.Dataset).WithMany().HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<Report>(e =>
        {
            e.ToTable("reports");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            e.HasOne(x => x.Dataset).WithMany().HasForeignKey(x => x.DatasetId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            e.HasQueryFilter(x => CurrentOrgId == null || x.OrganizationId == CurrentOrgId);
        });
    }
}
