using DataLens.Application.DTOs;
using FluentValidation;

namespace DataLens.Application.Validation;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(180);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one number.");
        RuleFor(x => x.OrganizationName).NotEmpty().MinimumLength(2).MaximumLength(120);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class UpdateOrganizationRequestValidator : AbstractValidator<UpdateOrganizationRequest>
{
    public UpdateOrganizationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Industry).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.DataRetentionDays).InclusiveBetween(30, 3650);
    }
}

public sealed class CreateWorkspaceRequestValidator : AbstractValidator<CreateWorkspaceRequest>
{
    public CreateWorkspaceRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class InviteMemberRequestValidator : AbstractValidator<InviteMemberRequest>
{
    private static readonly string[] AllowedRoles = ["Admin", "Analyst", "Viewer"];

    public InviteMemberRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(180);
        RuleFor(x => x.Role).Must(r => AllowedRoles.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Role must be Admin, Analyst, or Viewer.");
    }
}

public sealed class CreateForecastRequestValidator : AbstractValidator<CreateForecastRequest>
{
    private static readonly string[] AllowedModels = ["Baseline", "RandomForest", "GradientBoosting"];
    private static readonly string[] AllowedGranularities = ["daily", "weekly"];

    public CreateForecastRequestValidator()
    {
        RuleFor(x => x.DatasetId).NotEmpty();
        RuleFor(x => x.DateColumn).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TargetMetric).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ModelType).Must(m => AllowedModels.Contains(m, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.Granularity).Must(g => AllowedGranularities.Contains(g, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.HorizonDays).InclusiveBetween(1, 180);
        RuleFor(x => x.TestRatio).InclusiveBetween(0.1, 0.4);
    }
}

public sealed class DetectAnomaliesRequestValidator : AbstractValidator<DetectAnomaliesRequest>
{
    private static readonly string[] AllowedDetectors = ["IsolationForest", "ZScore"];

    public DetectAnomaliesRequestValidator()
    {
        RuleFor(x => x.DatasetId).NotEmpty();
        RuleFor(x => x.Metric).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Detector).Must(d => AllowedDetectors.Contains(d, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.Contamination).InclusiveBetween(0.005, 0.2);
        RuleFor(x => x.ZScoreThreshold).InclusiveBetween(1.5, 6.0);
    }
}

public sealed class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    private static readonly string[] AllowedTypes = ["ExecutiveSummary", "RevenueAnalysis", "ProductPerformance", "StorePerformance", "ForecastVsActual", "InventoryRisk"];
    private static readonly string[] AllowedFormats = ["CSV", "PDF"];

    public CreateReportRequestValidator()
    {
        RuleFor(x => x.DatasetId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(140);
        RuleFor(x => x.ReportType).Must(t => AllowedTypes.Contains(t, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.Format).Must(f => AllowedFormats.Contains(f, StringComparer.OrdinalIgnoreCase));
    }
}
