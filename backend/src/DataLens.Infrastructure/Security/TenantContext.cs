using DataLens.Application.Interfaces;
using DataLens.Domain.Enums;

namespace DataLens.Infrastructure.Security;

public sealed class TenantContext : ITenantContext
{
    private Guid? _overrideOrgId;
    private Guid? _overrideUserId;
    private string? _overrideEmail;
    private MemberRole? _overrideRole;

    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public Guid? OrganizationId { get; set; }
    public MemberRole? Role { get; set; }

    public bool IsAuthenticated => (_overrideOrgId ?? OrganizationId).HasValue;

    Guid? ITenantContext.UserId => _overrideUserId ?? UserId;
    string? ITenantContext.UserEmail => _overrideEmail ?? UserEmail;
    Guid? ITenantContext.OrganizationId => _overrideOrgId ?? OrganizationId;
    MemberRole? ITenantContext.Role => _overrideRole ?? Role;

    public void SetOverride(Guid organizationId, Guid? userId = null, string? userEmail = null, MemberRole? role = null)
    {
        _overrideOrgId = organizationId;
        _overrideUserId = userId;
        _overrideEmail = userEmail;
        _overrideRole = role;
    }

    public void ClearOverride()
    {
        _overrideOrgId = null;
        _overrideUserId = null;
        _overrideEmail = null;
        _overrideRole = null;
    }
}
