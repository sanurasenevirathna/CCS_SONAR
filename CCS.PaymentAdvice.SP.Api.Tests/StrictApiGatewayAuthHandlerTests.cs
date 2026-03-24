using System.Text.Encodings.Web;
using CCS.PaymentAdvice.SP.Api.Middleware;
using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class StrictApiGatewayAuthHandlerTests
{
    private static ApiGatewaySettings DefaultGatewayConfig() => new()
    {
        TrustedHeaderName = "X-Gateway-Auth",
        TrustedHeaderValue = "my-secret-value",
        InstitutionIdHeaderName = "X-Institution-Id"
    };

    private static async Task<AuthenticateResult> RunHandler(
        ApiGatewaySettings config,
        Action<HttpContext>? configureContext = null)
    {
        var settingsService = new Mock<ISystemSettingsService>();
        settingsService.Setup(s => s.GetGatewayConfigAsync())
            .ReturnsAsync(config);

        var options = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
        options.Setup(o => o.Get(StrictApiGatewayAuthHandler.SchemeName))
            .Returns(new AuthenticationSchemeOptions());

        var scheme = new AuthenticationScheme(
            StrictApiGatewayAuthHandler.SchemeName,
            "ApiGatewayStrict",
            typeof(StrictApiGatewayAuthHandler));

        var context = new DefaultHttpContext();
        configureContext?.Invoke(context);

        var handler = new StrictApiGatewayAuthHandler(
            options.Object,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            settingsService.Object);

        await handler.InitializeAsync(scheme, context);
        return await handler.AuthenticateAsync();
    }

    [Fact]
    public async Task ReturnsFailure_WhenTrustedHeaderMissing()
    {
        var config = DefaultGatewayConfig();

        var result = await RunHandler(config);

        Assert.False(result.Succeeded);
        Assert.Contains("Missing required header", result.Failure!.Message);
    }

    [Fact]
    public async Task ReturnsFailure_WhenTrustedHeaderValueInvalid()
    {
        var config = DefaultGatewayConfig();

        var result = await RunHandler(config, ctx =>
        {
            ctx.Request.Headers["X-Gateway-Auth"] = "wrong-value";
            ctx.Request.Headers["X-Institution-Id"] = "INST-1";
        });

        Assert.False(result.Succeeded);
        Assert.Contains("Invalid gateway authentication", result.Failure!.Message);
    }

    [Fact]
    public async Task ReturnsFailure_WhenInstitutionIdHeaderMissing()
    {
        var config = DefaultGatewayConfig();

        var result = await RunHandler(config, ctx =>
        {
            ctx.Request.Headers["X-Gateway-Auth"] = "my-secret-value";
        });

        Assert.False(result.Succeeded);
        Assert.Contains("X-Institution-Id", result.Failure!.Message);
    }

    [Fact]
    public async Task ReturnsSuccess_WhenAllHeadersValid()
    {
        var config = DefaultGatewayConfig();

        var result = await RunHandler(config, ctx =>
        {
            ctx.Request.Headers["X-Gateway-Auth"] = "my-secret-value";
            ctx.Request.Headers["X-Institution-Id"] = "INST-1";
        });

        Assert.True(result.Succeeded);
        var institutionClaim = result.Principal!.FindFirst("institution_id");
        Assert.NotNull(institutionClaim);
        Assert.Equal("INST-1", institutionClaim.Value);

        var authModeClaim = result.Principal.FindFirst("auth_mode");
        Assert.NotNull(authModeClaim);
        Assert.Equal("ApiGateway", authModeClaim.Value);
    }

    [Fact]
    public async Task ReturnsFailure_WhenTrustedHeaderValueEmpty()
    {
        var config = DefaultGatewayConfig();
        config.TrustedHeaderValue = string.Empty;

        var result = await RunHandler(config, ctx =>
        {
            ctx.Request.Headers["X-Gateway-Auth"] = string.Empty;
            ctx.Request.Headers["X-Institution-Id"] = "INST-1";
        });

        Assert.False(result.Succeeded);
        Assert.Contains("not configured", result.Failure!.Message);
    }
}
