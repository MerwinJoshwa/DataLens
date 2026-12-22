using DataLens.Application.Common;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Services;

public sealed class OrganizationService(
    IAppDbContext db,
    ITenantContext tenant,
    IPasswordHasher passwordHasher,
    IAuditService auditService)
{
    public async Task<OrganizationSummaryDto> GetOrganizationAsync(CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == orgId, ct)
            ?? throw new NotFoundException("Organization not found.");
        return new OrganizationSummaryDto(
            org.Id, org.Name, org.Slug, org.Industry, org.PlanTier, org.Currency, org.DataRetentionDays,
            tenant.Role?.ToString() ?? MemberRole.Viewer.ToString());
    }

    public async Task<OrganizationSummaryDto> UpdateOrganizationAsync(UpdateOrganizationRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "update organization settings");

        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == orgId, ct)
            ?? throw new NotFoundException("Organization not found.");

        if (org.DataRetentionDays != req.DataRetentionDays && tenant.Role != MemberRole.Owner)
        {
            throw new ForbiddenException("Only the organization Owner can modify data retention policies.");
        }

        org.Name = req.Name.Trim();
        org.Industry = req.Industry.Trim();
        org.Currency = req.Currency.Trim().ToUpperInvariant();
        org.DataRetentionDays = req.DataRetentionDays;
        org.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "organization.updated", "Organization", orgId.ToString(), req, ip, ct);
        return new OrganizationSummaryDto(
            org.Id, org.Name, org.Slug, org.Industry, org.PlanTier, org.Currency, org.DataRetentionDays,
            tenant.Role!.Value.ToString());
    }

    public async Task<IReadOnlyList<WorkspaceDto>> GetWorkspacesAsync(CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        return await db.Workspaces
            .Where(w => w.OrganizationId == orgId)
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.IsDefault, w.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<WorkspaceDto> CreateWorkspaceAsync(CreateWorkspaceRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "create workspaces");

        var name = req.Name.Trim();
        if (await db.Workspaces.AnyAsync(w => w.OrganizationId == orgId && w.Name == name, ct))
        {
            throw new ConflictException($"Workspace '{name}' already exists.");
        }

        var ws = new Workspace
        {
            OrganizationId = orgId,
            Name = name,
            Description = req.Description?.Trim(),
            IsDefault = false
        };
        db.Workspaces.Add(ws);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "workspace.created", "Workspace", ws.Id.ToString(), new { ws.Name }, ip, ct);
        return new WorkspaceDto(ws.Id, ws.Name, ws.Description, ws.IsDefault, ws.CreatedAt);
    }

    public async Task<IReadOnlyList<OrganizationMemberDto>> GetMembersAsync(CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        return await db.OrganizationMembers
            .Include(m => m.User)
            .Where(m => m.OrganizationId == orgId)
            .OrderByDescending(m => m.Role).ThenBy(m => m.CreatedAt)
            .Select(m => new OrganizationMemberDto(
                m.Id, m.UserId, m.User.FullName, m.User.Email,
                m.Role.ToString(), m.Status.ToString(), m.JoinedAt, m.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<OrganizationMemberDto> InviteMemberAsync(InviteMemberRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "invite team members");

        var email = req.Email.Trim().ToLowerInvariant();
        var role = Enum.Parse<MemberRole>(req.Role, ignoreCase: true);

        var user = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            // Create a pending invited account with an unusable random secret until password reset / onboarding
            user = new User
            {
                Email = email,
                FullName = string.IsNullOrWhiteSpace(req.FullName) ? email.Split('@')[0] : req.FullName.Trim(),
                PasswordHash = passwordHasher.Hash(Guid.NewGuid().ToString("N") + "!Aa1"),
                IsActive = true
            };
            db.Users.Add(user);
        }

        var existing = await db.OrganizationMembers
            .FirstOrDefaultAsync(m => m.OrganizationId == orgId && m.UserId == user.Id, ct);
        if (existing is not null)
        {
            throw new ConflictException("This user is already a member or has a pending invitation.");
        }

        var member = new OrganizationMember
        {
            OrganizationId = orgId,
            UserId = user.Id,
            Role = role,
            Status = MemberStatus.Invited,
            InvitedEmail = email
        };
        db.OrganizationMembers.Add(member);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "member.invited", "OrganizationMember", member.Id.ToString(), new { email, role = role.ToString() }, ip, ct);
        return new OrganizationMemberDto(
            member.Id, user.Id, user.FullName, user.Email,
            member.Role.ToString(), member.Status.ToString(), member.JoinedAt, member.CreatedAt);
    }

    public async Task<OrganizationMemberDto> UpdateMemberRoleAsync(Guid memberId, UpdateMemberRoleRequest req, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "update member roles");

        var member = await db.OrganizationMembers
            .Include(m => m.User)
            .FirstOrDefaultAsync(m => m.Id == memberId && m.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Team member not found.");

        if (member.Role == MemberRole.Owner)
        {
            throw new ForbiddenException("Owner role cannot be modified via this endpoint.");
        }

        if (!Enum.TryParse<MemberRole>(req.Role, true, out var newRole) || newRole == MemberRole.Owner)
        {
            throw new BadRequestAppException("Role must be Admin, Analyst, or Viewer.");
        }

        member.Role = newRole;
        member.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "member.role_updated", "OrganizationMember", member.Id.ToString(), new { role = newRole.ToString() }, ip, ct);
        return new OrganizationMemberDto(
            member.Id, member.UserId, member.User.FullName, member.User.Email,
            member.Role.ToString(), member.Status.ToString(), member.JoinedAt, member.CreatedAt);
    }

    public async Task RemoveMemberAsync(Guid memberId, string? ip, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        var userId = TenantGuard.RequireUserId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "remove team members");

        var member = await db.OrganizationMembers
            .FirstOrDefaultAsync(m => m.Id == memberId && m.OrganizationId == orgId, ct)
            ?? throw new NotFoundException("Team member not found.");

        if (member.Role == MemberRole.Owner)
        {
            throw new ForbiddenException("Cannot remove the organization Owner.");
        }

        db.OrganizationMembers.Remove(member);
        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(orgId, userId, tenant.UserEmail, "member.removed", "OrganizationMember", memberId.ToString(), null, ip, ct);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(int page, int pageSize, string? actionFilter, CancellationToken ct)
    {
        var orgId = TenantGuard.RequireOrgId(tenant);
        TenantGuard.RequireRole(tenant, MemberRole.Admin, "view audit logs");

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.AuditLogs.Where(a => a.OrganizationId == orgId);
        if (!string.IsNullOrWhiteSpace(actionFilter))
        {
            var term = actionFilter.Trim().ToLower();
            query = query.Where(a => a.Action.ToLower().Contains(term) || a.EntityType.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(
                a.Id, a.UserId, a.UserEmail, a.Action, a.EntityType,
                a.EntityId, a.MetadataJson, a.IpAddress, a.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(items, total, page, pageSize);
    }
}
