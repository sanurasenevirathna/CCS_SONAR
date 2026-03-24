using System.Security.Claims;
using System.Text.Encodings.Web;
using CCS.PaymentAdvice.SP.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Middleware;

public class StrictApiGatewayAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiGatewayStrict";

    private readonly ISystemSettingsService _settingsService;

    public StrictApiGatewayAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISystemSettingsService settingsService)
        : base(options, logger, encoder)
    {
        _settingsService = settingsService;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var gatewayConfig = await _settingsService.GetGatewayConfigAsync();

        if (string.IsNullOrWhiteSpace(gatewayConfig.TrustedHeaderValue))
            return AuthenticateResult.Fail("Gateway trusted header value is not configured.");

        if (!Request.Headers.TryGetValue(gatewayConfig.TrustedHeaderName, out var headerValue))
            return AuthenticateResult.Fail($"Missing required header: {gatewayConfig.TrustedHeaderName}");

        if (!string.Equals(headerValue.ToString(), gatewayConfig.TrustedHeaderValue, StringComparison.Ordinal))
            return AuthenticateResult.Fail("Invalid gateway authentication header value.");

        if (!Request.Headers.TryGetValue(gatewayConfig.InstitutionIdHeaderName, out var institutionId)
            || string.IsNullOrWhiteSpace(institutionId.ToString()))
        {
            return AuthenticateResult.Fail($"Missing required header: {gatewayConfig.InstitutionIdHeaderName}");
        }

        var claims = new[]
        {
            new Claim("institution_id", institutionId.ToString()!),
            new Claim(ClaimTypes.Name, institutionId.ToString()!),
            new Claim("auth_mode", "ApiGateway")
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        Logger.LogInformation(
            "API Gateway authentication successful for institution '{InstitutionId}'",
            institutionId.ToString());

        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/json";
        return Response.WriteAsJsonAsync(new
        {
            status = "UNAUTHORIZED",
            message = "You are not authorized to access this resource. Gateway authentication failed.",
            timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
        });
    }
}
