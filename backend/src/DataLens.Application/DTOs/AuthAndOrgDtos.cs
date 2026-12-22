namespace DataLens.Application.DTOs;

public sealed record RegisterRequest(
    string FullName,
    string Email,
    string Password,
    string OrganizationName,
    string? Industry = null);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string? RefreshToken = null);

public sealed record LogoutRequest(string? RefreshToken = null);

public sealed record SwitchOrganizationRequest(Guid OrganizationId);

public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    Guid ActiveOrganizationId,
    string ActiveOrganizationName);

public sealed record OrganizationSummaryDto(
    Guid Id,
    string Name,
    string Slug,
    string Industry,
    string PlanTier,
    string Currency,
    int DataRetentionDays,
    string Role);

public sealed record WorkspaceDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsDefault,
    DateTimeOffset CreatedAt);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    UserSummaryDto User,
    IReadOnlyList<OrganizationSummaryDto> Organizations,
    IReadOnlyList<WorkspaceDto> Workspaces);

public sealed record CurrentSessionDto(
    UserSummaryDto User,
    OrganizationSummaryDto ActiveOrganization,
    IReadOnlyList<OrganizationSummaryDto> Organizations,
    IReadOnlyList<WorkspaceDto> Workspaces);

public sealed record UpdateOrganizationRequest(
    string Name,
    string Industry,
    string Currency,
    int DataRetentionDays);

public sealed record CreateWorkspaceRequest(string Name, string? Description = null);

public sealed record OrganizationMemberDto(
    Guid Id,
    Guid UserId,
    string FullName,
    string Email,
    string Role,
    string Status,
    DateTimeOffset? JoinedAt,
    DateTimeOffset CreatedAt);

public sealed record InviteMemberRequest(string Email, string Role, string? FullName = null);

public sealed record UpdateMemberRoleRequest(string Role);

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityType,
    string EntityId,
    string MetadataJson,
    string? IpAddress,
    DateTimeOffset CreatedAt);
