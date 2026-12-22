using DataLens.Application.Interfaces;
using DataLens.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace DataLens.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<AuthService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<DatasetService>();
        services.AddScoped<AnalyticsService>();
        services.AddScoped<ForecastService>();
        services.AddScoped<AnomalyService>();
        services.AddScoped<ReportService>();
        services.AddScoped<IJobProcessor, JobProcessor>();
        return services;
    }
}
