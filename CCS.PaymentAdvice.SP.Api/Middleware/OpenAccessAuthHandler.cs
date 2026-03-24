using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Middleware;

public class OpenAccessAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "OpenAccess";

    public OpenAccessAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var institutionId = Request.Headers["X-Institution-Id"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(institutionId))
            institutionId = "open-access";

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "anonymous"),
            new Claim(ClaimTypes.NameIdentifier, "anonymous"),
            new Claim("institution_id", institutionId),
            new Claim("auth_mode", "SecurityDisabled")
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
