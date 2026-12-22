using DataLens.Application.Common;
using DataLens.Application.DTOs;
using DataLens.Application.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataLens.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthService authService,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        await registerValidator.ValidateAndThrowAsync(request, ct);
        var result = await authService.RegisterAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        SetRefreshCookie(result.RefreshToken);
        return Created("/api/auth/me", new ApiResponse<AuthResponse>(result));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        await loginValidator.ValidateAndThrowAsync(request, ct);
        var result = await authService.LoginAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new ApiResponse<AuthResponse>(result));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh([FromBody] RefreshRequest? request, CancellationToken ct)
    {
        var token = request?.RefreshToken ?? Request.Cookies["dl_refresh"];
        var result = await authService.RefreshAsync(token, ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new ApiResponse<AuthResponse>(result));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken ct)
    {
        var token = request?.RefreshToken ?? Request.Cookies["dl_refresh"];
        await authService.LogoutAsync(token, ct);
        Response.Cookies.Delete("dl_refresh");
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<CurrentSessionDto>>> Me(CancellationToken ct)
    {
        var session = await authService.GetCurrentSessionAsync(ct);
        return Ok(new ApiResponse<CurrentSessionDto>(session));
    }

    [HttpPost("switch-organization")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> SwitchOrganization([FromBody] SwitchOrganizationRequest request, CancellationToken ct)
    {
        var result = await authService.SwitchOrganizationAsync(request.OrganizationId, ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new ApiResponse<AuthResponse>(result));
    }

    private void SetRefreshCookie(string token)
    {
        Response.Cookies.Append("dl_refresh", token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });
    }
}

[ApiController]
[Route("api/organization")]
[Authorize]
public sealed class OrganizationController(
    OrganizationService orgService,
    IValidator<UpdateOrganizationRequest> updateValidator,
    IValidator<CreateWorkspaceRequest> workspaceValidator,
    IValidator<InviteMemberRequest> inviteValidator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<OrganizationSummaryDto>>> Get(CancellationToken ct) =>
        Ok(new ApiResponse<OrganizationSummaryDto>(await orgService.GetOrganizationAsync(ct)));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<OrganizationSummaryDto>>> Update([FromBody] UpdateOrganizationRequest request, CancellationToken ct)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);
        return Ok(new ApiResponse<OrganizationSummaryDto>(
            await orgService.UpdateOrganizationAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct)));
    }

    [HttpGet("workspaces")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkspaceDto>>>> Workspaces(CancellationToken ct) =>
        Ok(new ApiResponse<IReadOnlyList<WorkspaceDto>>(await orgService.GetWorkspacesAsync(ct)));

    [HttpPost("workspaces")]
    public async Task<ActionResult<ApiResponse<WorkspaceDto>>> CreateWorkspace([FromBody] CreateWorkspaceRequest request, CancellationToken ct)
    {
        await workspaceValidator.ValidateAndThrowAsync(request, ct);
        var ws = await orgService.CreateWorkspaceAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Created($"/api/organization/workspaces/{ws.Id}", new ApiResponse<WorkspaceDto>(ws));
    }

    [HttpGet("members")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OrganizationMemberDto>>>> Members(CancellationToken ct) =>
        Ok(new ApiResponse<IReadOnlyList<OrganizationMemberDto>>(await orgService.GetMembersAsync(ct)));

    [HttpPost("invitations")]
    public async Task<ActionResult<ApiResponse<OrganizationMemberDto>>> Invite([FromBody] InviteMemberRequest request, CancellationToken ct)
    {
        await inviteValidator.ValidateAndThrowAsync(request, ct);
        var member = await orgService.InviteMemberAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Created($"/api/organization/members/{member.Id}", new ApiResponse<OrganizationMemberDto>(member));
    }

    [HttpPut("members/{memberId:guid}/role")]
    public async Task<ActionResult<ApiResponse<OrganizationMemberDto>>> UpdateMemberRole(Guid memberId, [FromBody] UpdateMemberRoleRequest request, CancellationToken ct) =>
        Ok(new ApiResponse<OrganizationMemberDto>(
            await orgService.UpdateMemberRoleAsync(memberId, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct)));

    [HttpDelete("members/{memberId:guid}")]
    public async Task<IActionResult> RemoveMember(Guid memberId, CancellationToken ct)
    {
        await orgService.RemoveMemberAsync(memberId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<ApiResponse<PagedResult<AuditLogDto>>>> AuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? action = null,
        CancellationToken ct = default) =>
        Ok(new ApiResponse<PagedResult<AuditLogDto>>(await orgService.GetAuditLogsAsync(page, pageSize, action, ct)));
}
