using System.Text.RegularExpressions;
using DataLens.Application.DTOs;
using DataLens.Application.Interfaces;
using DataLens.Domain.Entities;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DataLens.Application.Services;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtService,
    IAuditService auditService,
    ITenantContext tenant)
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest req, string? ipAddress, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            throw new ConflictException("An account with this email address already exists.");
        }

        var slugBase = Regex.Replace(req.OrganizationName.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrEmpty(slugBase)) slugBase = "org";
        var slug = $"{slugBase}-{Guid.NewGuid().ToString("N")[..6]}";

        var org = new Organization
        {
            Name = req.OrganizationName.Trim(),
            Slug = slug,
            Industry = string.IsNullOrWhiteSpace(req.Industry) ? "Retail" : req.Industry.Trim(),
            PlanTier = "Growth",
            Currency = "USD",
            DataRetentionDays = 365
        };

        var user = new User
        {
            Email = email,
            FullName = req.FullName.Trim(),
            PasswordHash = passwordHasher.Hash(req.Password),
            IsActive = true,
            LastLoginAt = DateTimeOffset.UtcNow
        };

        var workspace = new Workspace
        {
            OrganizationId = org.Id,
            Name = "Primary Workspace",
            Description = "Default workspace for business analytics and forecasting.",
            IsDefault = true
        };

        var member = new OrganizationMember
        {
            OrganizationId = org.Id,
            UserId = user.Id,
            Role = MemberRole.Owner,
            Status = MemberStatus.Active,
            JoinedAt = DateTimeOffset.UtcNow
        };

        db.Organizations.Add(org);
        db.Users.Add(user);
        db.Workspaces.Add(workspace);
        db.OrganizationMembers.Add(member);

        var (accessToken, accessExp) = jwtService.CreateAccessToken(user, org, MemberRole.Owner);
        var (plainRefresh, refreshHash, refreshExp) = jwtService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            ActiveOrganizationId = org.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExp
        });

        await db.SaveChangesAsync(ct);

        await auditService.LogAsync(org.Id, user.Id, user.Email, "organization.created", "Organization", org.Id.ToString(), new { org.Name }, ipAddress, ct);

        return new AuthResponse(
            accessToken,
            accessExp,
            plainRefresh,
            new UserSummaryDto(user.Id, user.Email, user.FullName, MemberRole.Owner.ToString(), org.Id, org.Name),
            [ToOrgSummary(org, MemberRole.Owner)],
            [new WorkspaceDto(workspace.Id, workspace.Name, workspace.Description, workspace.IsDefault, workspace.CreatedAt)]);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, string? ipAddress, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null || !user.IsActive || !passwordHasher.Verify(req.Password, user.PasswordHash))
        {
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == user.Id && m.Status == MemberStatus.Active)
            .OrderByDescending(m => m.Role)
            .ToListAsync(ct);

        if (memberships.Count == 0)
        {
            throw new ForbiddenException("Your account is not an active member of any organization.");
        }

        var primary = memberships[0];
        user.LastLoginAt = DateTimeOffset.UtcNow;

        var (accessToken, accessExp) = jwtService.CreateAccessToken(user, primary.Organization, primary.Role);
        var (plainRefresh, refreshHash, refreshExp) = jwtService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            ActiveOrganizationId = primary.OrganizationId,
            TokenHash = refreshHash,
            ExpiresAt = refreshExp
        });
        await db.SaveChangesAsync(ct);

        var workspaces = await db.Workspaces
            .IgnoreQueryFilters()
            .Where(w => w.OrganizationId == primary.OrganizationId)
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.IsDefault, w.CreatedAt))
            .ToListAsync(ct);

        await auditService.LogAsync(primary.OrganizationId, user.Id, user.Email, "auth.login", "User", user.Id.ToString(), null, ipAddress, ct);

        return new AuthResponse(
            accessToken,
            accessExp,
            plainRefresh,
            new UserSummaryDto(user.Id, user.Email, user.FullName, primary.Role.ToString(), primary.OrganizationId, primary.Organization.Name),
            memberships.Select(m => ToOrgSummary(m.Organization, m.Role)).ToList(),
            workspaces);
    }

    public async Task<AuthResponse> RefreshAsync(string? plainRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(plainRefreshToken))
        {
            throw new UnauthorizedAppException("Refresh token is missing.");
        }

        var hash = jwtService.HashRefreshToken(plainRefreshToken);
        var stored = await db.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);

        if (stored is null || !stored.IsActive || !stored.User.IsActive)
        {
            throw new UnauthorizedAppException("Refresh token is invalid or expired.");
        }

        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == stored.UserId && m.Status == MemberStatus.Active)
            .ToListAsync(ct);

        var active = memberships.FirstOrDefault(m => m.OrganizationId == stored.ActiveOrganizationId)
            ?? memberships.FirstOrDefault()
            ?? throw new ForbiddenException("No active organization membership found.");

        var (newAccess, accessExp) = jwtService.CreateAccessToken(stored.User, active.Organization, active.Role);
        var (newPlainRefresh, newRefreshHash, refreshExp) = jwtService.CreateRefreshToken();

        stored.RevokedAt = DateTimeOffset.UtcNow;
        stored.ReplacedByTokenHash = newRefreshHash;
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = stored.UserId,
            ActiveOrganizationId = active.OrganizationId,
            TokenHash = newRefreshHash,
            ExpiresAt = refreshExp
        });
        await db.SaveChangesAsync(ct);

        var workspaces = await db.Workspaces
            .IgnoreQueryFilters()
            .Where(w => w.OrganizationId == active.OrganizationId)
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.IsDefault, w.CreatedAt))
            .ToListAsync(ct);

        return new AuthResponse(
            newAccess,
            accessExp,
            newPlainRefresh,
            new UserSummaryDto(stored.User.Id, stored.User.Email, stored.User.FullName, active.Role.ToString(), active.OrganizationId, active.Organization.Name),
            memberships.Select(m => ToOrgSummary(m.Organization, m.Role)).ToList(),
            workspaces);
    }

    public async Task LogoutAsync(string? plainRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(plainRefreshToken)) return;
        var hash = jwtService.HashRefreshToken(plainRefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);
        if (stored is not null && stored.RevokedAt is null)
        {
            stored.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<AuthResponse> SwitchOrganizationAsync(Guid targetOrgId, CancellationToken ct)
    {
        var userId = TenantGuard.RequireUserId(tenant);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == userId && m.Status == MemberStatus.Active)
            .ToListAsync(ct);

        var target = memberships.FirstOrDefault(m => m.OrganizationId == targetOrgId)
            ?? throw new ForbiddenException("You do not have access to the requested organization.");

        var (access, accessExp) = jwtService.CreateAccessToken(user, target.Organization, target.Role);
        var (plainRefresh, refreshHash, refreshExp) = jwtService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            ActiveOrganizationId = target.OrganizationId,
            TokenHash = refreshHash,
            ExpiresAt = refreshExp
        });
        await db.SaveChangesAsync(ct);

        var workspaces = await db.Workspaces
            .IgnoreQueryFilters()
            .Where(w => w.OrganizationId == target.OrganizationId)
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.IsDefault, w.CreatedAt))
            .ToListAsync(ct);

        return new AuthResponse(
            access,
            accessExp,
            plainRefresh,
            new UserSummaryDto(user.Id, user.Email, user.FullName, target.Role.ToString(), target.OrganizationId, target.Organization.Name),
            memberships.Select(m => ToOrgSummary(m.Organization, m.Role)).ToList(),
            workspaces);
    }

    public async Task<CurrentSessionDto> GetCurrentSessionAsync(CancellationToken ct)
    {
        var userId = TenantGuard.RequireUserId(tenant);
        var orgId = TenantGuard.RequireOrgId(tenant);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == userId && m.Status == MemberStatus.Active)
            .ToListAsync(ct);

        var active = memberships.FirstOrDefault(m => m.OrganizationId == orgId)
            ?? throw new ForbiddenException("Active organization membership not found.");

        var workspaces = await db.Workspaces
            .Where(w => w.OrganizationId == orgId)
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name, w.Description, w.IsDefault, w.CreatedAt))
            .ToListAsync(ct);

        return new CurrentSessionDto(
            new UserSummaryDto(user.Id, user.Email, user.FullName, active.Role.ToString(), active.OrganizationId, active.Organization.Name),
            ToOrgSummary(active.Organization, active.Role),
            memberships.Select(m => ToOrgSummary(m.Organization, m.Role)).ToList(),
            workspaces);
    }

    private static OrganizationSummaryDto ToOrgSummary(Organization org, MemberRole role) =>
        new(org.Id, org.Name, org.Slug, org.Industry, org.PlanTier, org.Currency, org.DataRetentionDays, role.ToString());
}
