using DataLens.Application.Interfaces;
using DataLens.Infrastructure.Persistence;
using DataLens.Infrastructure.Security;
using DataLens.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DataLens.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<AnalyticsServiceOptions>(configuration.GetSection(AnalyticsServiceOptions.SectionName));

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        var provider = configuration["Database:Provider"] ?? "PostgreSQL";
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)
                ? "Data Source=datalens.db"
                : "Host=localhost;Port=5432;Database=datalens;Username=datalens;Password=datalens_dev_password");

        services.AddDbContext<DataLensDbContext>(options =>
        {
            if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(DataLensDbContext).Assembly.FullName);
                    npgsql.EnableRetryOnFailure(3);
                });
            }
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<DataLensDbContext>());
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IAuditService, AuditService>();

        var analyticsOpts = configuration.GetSection(AnalyticsServiceOptions.SectionName).Get<AnalyticsServiceOptions>()
            ?? new AnalyticsServiceOptions();

        services.AddHttpClient<IAnalyticsServiceClient, AnalyticsServiceClient>(client =>
        {
            client.BaseAddress = new Uri(analyticsOpts.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(analyticsOpts.TimeoutSeconds, 10, 300));
            client.DefaultRequestHeaders.Add("X-Service-Key", analyticsOpts.ServiceKey);
        });

        return services;
    }
}
