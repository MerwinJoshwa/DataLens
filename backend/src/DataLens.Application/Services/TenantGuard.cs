using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using DataLens.Application.Interfaces;

namespace DataLens.Application.Services;

internal static class TenantGuard
{
    public static Guid RequireOrgId(ITenantContext tenant) =>
        tenant.OrganizationId ?? throw new UnauthorizedAppException("Authenticated organization context is required.");

    public static Guid RequireUserId(ITenantContext tenant) =>
        tenant.UserId ?? throw new UnauthorizedAppException("Authenticated user context is required.");

    public static void RequireRole(ITenantContext tenant, MemberRole minimumRole, string actionDescription)
    {
        if (tenant.Role is null || tenant.Role.Value < minimumRole)
        {
            throw new ForbiddenException($"Role '{tenant.Role?.ToString() ?? "None"}' cannot {actionDescription}. Required: {minimumRole} or higher.");
        }
    }
}
