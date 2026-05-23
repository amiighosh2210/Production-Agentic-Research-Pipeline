using Core.Interfaces;

namespace Api.Middleware;

/// <summary>
/// Middleware to extract tenant ID from HTTP request and set it in the tenant context.
/// Supports multiple tenant identification strategies:
/// 1. X-Tenant-ID header (highest priority)
/// 2. JWT claim 'tenant_id' (if authenticated)
/// 3. Default tenant for development (lowest priority)
/// </summary>
public class TenantMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantMiddleware> _logger;
    private static readonly Guid DefaultTenantId = new Guid("00000000-0000-0000-0000-000000000001");

    public TenantMiddleware(RequestDelegate next, ILogger<TenantMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        try
        {
            // Strategy 1: X-Tenant-ID header (explicit tenant override)
            if (context.Request.Headers.TryGetValue("X-Tenant-ID", out var tenantIdHeader))
            {
                if (Guid.TryParse(tenantIdHeader.ToString(), out var tenantId))
                {
                    tenantContext.SetTenantId(tenantId);
                    _logger.LogInformation("Tenant context set from X-Tenant-ID header: {TenantId}", tenantId);
                }
                else
                {
                    _logger.LogWarning("Invalid X-Tenant-ID header format: {Header}", tenantIdHeader.ToString());
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "Invalid tenant ID format",
                        message = "X-Tenant-ID header must be a valid GUID"
                    });
                    return;
                }
            }
            // Strategy 2: JWT claim (for authenticated requests)
            else if (context.User.Identity?.IsAuthenticated == true)
            {
                var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
                if (!string.IsNullOrEmpty(tenantClaim) && Guid.TryParse(tenantClaim, out var tenantId))
                {
                    tenantContext.SetTenantId(tenantId);
                    _logger.LogInformation("Tenant context set from JWT claim: {TenantId}", tenantId);
                }
                else
                {
                    _logger.LogWarning("User authenticated but no valid tenant_id claim found");
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "Tenant not found",
                        message = "Authenticated user must have a valid tenant_id claim"
                    });
                    return;
                }
            }
            // Strategy 3: Default tenant (development only - should be removed in production!)
            else
            {
                tenantContext.SetTenantId(DefaultTenantId);
                _logger.LogWarning(
                    "Using default tenant for unauthenticated request. " +
                    "Path: {Path}, Method: {Method}, TenantId: {TenantId}",
                    context.Request.Path,
                    context.Request.Method,
                    DefaultTenantId
                );
            }

            // Continue to next middleware
            await _next(context);
        }
        catch (ArgumentException ex)
        {
            _logger.LogError(ex, "Error setting tenant context");
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Invalid tenant",
                message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in TenantMiddleware");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Internal server error",
                message = "An error occurred while processing the tenant context"
            });
        }
    }
}

/// <summary>
/// Extension methods for easy registration of TenantMiddleware.
/// </summary>
public static class TenantMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContext(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<TenantMiddleware>();
    }
}
