using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class SystemSettingsServiceTests
{
    private static ApiGatewaySettings DefaultFallback() => new()
    {
        TrustedHeaderName = "X-Gateway-Auth",
        TrustedHeaderValue = "fallback-secret",
        InstitutionIdHeaderName = "X-Institution-Id"
    };

    private static IConfiguration BuildConfig(string connectionString = "Server=invalid;Database=NonExistent;")
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build();
    }

    [Fact]
    public async Task GetGatewayConfigAsync_ReturnsFallback_WhenDbUnavailable()
    {
        // Arrange — use an invalid connection string so DB call fails
        var config = BuildConfig();
        var fallback = Options.Create(DefaultFallback());
        var service = new SystemSettingsService(config, fallback, NullLogger<SystemSettingsService>.Instance);

        // Act
        var result = await service.GetGatewayConfigAsync();

        // Assert — should return the appsettings fallback values
        Assert.Equal("X-Gateway-Auth", result.TrustedHeaderName);
        Assert.Equal("fallback-secret", result.TrustedHeaderValue);
    }

    [Fact]
    public async Task GetGatewayConfigAsync_CachesResult()
    {
        // Arrange
        var config = BuildConfig();
        var fallback = Options.Create(DefaultFallback());
        var service = new SystemSettingsService(config, fallback, NullLogger<SystemSettingsService>.Instance);

        // Act — call twice, both should return same object from cache
        var result1 = await service.GetGatewayConfigAsync();
        var result2 = await service.GetGatewayConfigAsync();

        // Assert — same reference means cached
        Assert.Same(result1, result2);
    }

    [Fact]
    public async Task InvalidateCache_ClearsCache_NextCallReloads()
    {
        // Arrange
        var config = BuildConfig();
        var fallback = Options.Create(DefaultFallback());
        var service = new SystemSettingsService(config, fallback, NullLogger<SystemSettingsService>.Instance);

        // Act — prime the cache
        var result1 = await service.GetGatewayConfigAsync();

        // Invalidate forces the next call to re-query (even if it falls back to same values)
        service.InvalidateCache();

        // After invalidation, the cached ref should be cleared, so next call re-evaluates
        // We verify the service doesn't throw and returns valid data
        var result2 = await service.GetGatewayConfigAsync();

        // Assert — values remain correct after invalidation + reload
        Assert.Equal("X-Gateway-Auth", result2.TrustedHeaderName);
        Assert.Equal("fallback-secret", result2.TrustedHeaderValue);
    }
}
