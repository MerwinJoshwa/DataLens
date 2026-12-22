using System.Security.Claims;
using System.Text.Json;
using DataLens.Application.Interfaces;
using DataLens.Domain.Enums;
using DataLens.Domain.Exceptions;
using DataLens.Infrastructure.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace DataLens.Api.Middleware;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DomainException ex)
        {
            await WriteProblemAsync(context, ex.StatusCode, ex.Message);
        }
        catch (ValidationException ex)
        {
            var errors = ex.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage).ToArray());
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "Validation failed.", errors);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, "An unexpected server error occurred.");
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string detail, object? errors = null)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        var problem = new
        {
            type = $"https://httpstatuses.com/{statusCode}",
            title = statusCode switch
            {
                400 => "Bad Request",
                401 => "Unauthorized",
                403 => "Forbidden",
                404 => "Not Found",
                409 => "Conflict",
                _ => "Internal Server Error"
            },
            status = statusCode,
            detail,
            errors,
            traceId = context.TraceIdentifier
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var sub = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
            var org = context.User.FindFirstValue("org_id");
            var email = context.User.FindFirstValue(ClaimTypes.Email) ?? context.User.FindFirstValue("email");
            var roleStr = context.User.FindFirstValue(ClaimTypes.Role);

            if (Guid.TryParse(sub, out var userId)) tenantContext.UserId = userId;
            if (Guid.TryParse(org, out var orgId)) tenantContext.OrganizationId = orgId;
            tenantContext.UserEmail = email;
            if (Enum.TryParse<MemberRole>(roleStr, true, out var role)) tenantContext.Role = role;
        }
        await next(context);
    }
}
