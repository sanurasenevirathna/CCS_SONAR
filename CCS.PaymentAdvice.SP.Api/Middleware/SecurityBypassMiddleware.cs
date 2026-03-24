using System.Security.Claims;
using CCS.PaymentAdvice.SP.Api.Services;

namespace CCS.PaymentAdvice.SP.Api.Middleware;

/// <summary>
/// Centralized security check: when SecurityEnabled=false, bypasses auth for all API endpoints.
/// Placed early in the pipeline — before UseAuthentication/UseAuthorization.
/// </summary>
public class SecurityBypassMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SecurityBypassMiddleware> _logger;

    public SecurityBypassMiddleware(RequestDelegate next, ILogger<SecurityBypassMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ISystemSettingsService settingsService)
    {
        var securityEnabled = await settingsService.IsSecurityEnabledAsync();

        if (!securityEnabled)
        {
            _logger.LogWarning("SecurityEnabled=false — request proceeding without auth enforcement. Path={Path}", context.Request.Path);

            // Set a synthetic identity so [Authorize] attributes don't block
            var claims = new[]
            {
                new Claim(ClaimTypes.Name, "anonymous"),
                new Claim("institution_id", context.Request.Headers["X-Institution-Id"].FirstOrDefault() ?? "open-access"),
                new Claim("auth_mode", "SecurityDisabled")
            };
            var identity = new ClaimsIdentity(claims, "SecurityBypassed");
            context.User = new ClaimsPrincipal(identity);
        }

        await _next(context);
    }
}
