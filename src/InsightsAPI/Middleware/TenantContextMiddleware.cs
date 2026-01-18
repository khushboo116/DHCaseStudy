using System.Security.Claims;

namespace InsightsAPI.Middleware;

/// <summary>
/// Middleware to extract and validate tenant context from JWT token
/// </summary>
public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantContextMiddleware> _logger;

    public TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context, Services.ITenantService tenantService)
    {
        // Extract tenant ID from JWT claims or header
        var tenantId = ExtractTenantId(context);

        if (!string.IsNullOrEmpty(tenantId))
        {
            // Validate tenant exists and is active
            if (!await tenantService.IsActiveAsync(tenantId))
            {
                _logger.LogWarning("Inactive or invalid tenant attempted access: {TenantId}", tenantId);
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    status = "error",
                    message = "Tenant is inactive or does not exist",
                    code = "TENANT_INACTIVE"
                });
                return;
            }

            // Set tenant context for downstream middleware/services
            context.Items["TenantId"] = tenantId;
            
            _logger.LogDebug("Tenant context set: {TenantId}", tenantId);
        }

        await _next(context);
    }

    private string? ExtractTenantId(HttpContext context)
    {
        // Try to extract from JWT claims
        var tenantIdClaim = context.User.FindFirst("tenant_id")?.Value 
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!string.IsNullOrEmpty(tenantIdClaim))
        {
            return tenantIdClaim;
        }

        // Fallback: extract from custom header
        if (context.Request.Headers.TryGetValue("X-Tenant-Id", out var tenantIdHeader))
        {
            return tenantIdHeader.FirstOrDefault();
        }

        return null;
    }
}
