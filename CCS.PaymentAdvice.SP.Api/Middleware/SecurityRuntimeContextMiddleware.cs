using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Settings;

namespace CCS.PaymentAdvice.SP.Api.Middleware;

public class SecurityRuntimeContextMiddleware
{
    public const string SecurityEnabledItemKey = "__SecurityEnabled";
    public const string GatewayConfigItemKey = "__GatewayConfig";

    private readonly RequestDelegate _next;

    public SecurityRuntimeContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ISystemSettingsService settingsService)
    {
        var securityEnabled = await settingsService.IsSecurityEnabledAsync();
        var gatewayConfig = await settingsService.GetGatewayConfigAsync();

        context.Items[SecurityEnabledItemKey] = securityEnabled;
        context.Items[GatewayConfigItemKey] = gatewayConfig;

        await _next(context);
    }

    public static bool ResolveSecurityEnabled(HttpContext context)
    {
        if (context.Items.TryGetValue(SecurityEnabledItemKey, out var value) && value is bool securityEnabled)
            return securityEnabled;

        return true;
    }

    public static ApiGatewaySettings? ResolveGatewayConfig(HttpContext context)
    {
        if (context.Items.TryGetValue(GatewayConfigItemKey, out var value) && value is ApiGatewaySettings settings)
            return settings;

        return null;
    }
}
