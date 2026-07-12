using Specimen.Data;

namespace Specimen.Middleware;

/// <summary>
/// Middleware to extract tenant context from request headers and populate ITenantContext
/// In production, this would extract from JWT claims
/// </summary>
public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantContextMiddleware> _logger;

    public TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        // Extract tenant ID from header (in production, this would come from JWT claims)
        if (context.Request.Headers.TryGetValue("X-Tenant-Id", out var tenantIdValue))
        {
            if (int.TryParse(tenantIdValue.ToString(), out var tenantId))
            {
                ((TenantContext)tenantContext).TenantId = tenantId;
                _logger.LogDebug("Request scoped to tenant {TenantId}", tenantId);
            }
            else
            {
                _logger.LogWarning("Invalid X-Tenant-Id header value: {Value}", tenantIdValue);
            }
        }

        // Extract user ID from header (in production, this would come from JWT claims)
        if (context.Request.Headers.TryGetValue("X-User-Id", out var userIdValue))
        {
            ((TenantContext)tenantContext).UserId = userIdValue.ToString();
            _logger.LogDebug("Request scoped to user {UserId}", userIdValue);
        }

        // If no tenant context is provided for API calls (except health checks), return 400
        if (!tenantContext.TenantId.HasValue &&
            context.Request.Path.StartsWithSegments("/api") &&
            !context.Request.Path.StartsWithSegments("/api/health"))
        {
            _logger.LogWarning("API request without tenant context: {Path}", context.Request.Path);
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Missing tenant context",
                message = "X-Tenant-Id header is required for all API requests"
            });
            return;
        }

        await _next(context);
    }
}

public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContext(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<TenantContextMiddleware>();
    }
}
