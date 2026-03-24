using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Settings;
using CCS.PaymentAdvice.SP.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class AuthServiceTests
{
    private readonly FakeAuthRepository _repository;
    private readonly IOptions<JwtSettings> _jwtSettings;
    private readonly AuthService _authService;

    public AuthServiceTests()
    {
        _repository = new FakeAuthRepository();
        _jwtSettings = Options.Create(new JwtSettings
        {
            SecretKey = "super-secret-key-that-must-be-at-least-thirty-two-bytes-long",
            Issuer = "test-issuer",
            Audience = "test-audience",
            TokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        });

        _authService = new AuthService(_jwtSettings, _repository, NullLogger<AuthService>.Instance);
    }

    private static string ComputeSha256Hash(string rawData)
    {
        using var sha256Hash = SHA256.Create();
        byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(rawData));
        var builder = new StringBuilder();
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2"));
        }
        return builder.ToString();
    }

    [Fact]
    public async Task GenerateTokenAsync_WithValidCredentials_ReturnsTokenResponse()
    {
        // Arrange
        string plainApiKey = "valid-api-key";
        string hash = ComputeSha256Hash(plainApiKey);
        _repository.SeedInstitution("INST-1", "Test Institution", hash);

        var request = new TokenRequest { InstitutionId = "INST-1", ApiKey = plainApiKey };

        // Act
        var result = await _authService.GenerateTokenAsync(request);

        // Assert
        Assert.Null(result.Error);
        Assert.NotNull(result.Success);
        Assert.Equal("INST-1", result.Success.InstitutionId);
        Assert.NotEmpty(result.Success.AccessToken);
        Assert.NotEmpty(result.Success.RefreshToken);
    }

    [Fact]
    public async Task GenerateTokenAsync_WithInvalidCredentials_ReturnsError()
    {
        // Arrange
        string plainApiKey = "valid-api-key";
        string hash = ComputeSha256Hash(plainApiKey);
        _repository.SeedInstitution("INST-1", "Test Institution", hash);

        var request = new TokenRequest { InstitutionId = "INST-1", ApiKey = "wrong-api-key" };

        // Act
        var result = await _authService.GenerateTokenAsync(request);

        // Assert
        Assert.Null(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal("UNAUTHORIZED", result.Error.Status);
    }

    [Fact]
    public async Task GenerateTokenAsync_WithWrongApiKey_Returns401WithNoException()
    {
        // Arrange — seed a valid institution, then use a wrong key
        string plainApiKey = "correct-api-key";
        string hash = ComputeSha256Hash(plainApiKey);
        _repository.SeedInstitution("INST-2", "Bank Two", hash);

        var request = new TokenRequest { InstitutionId = "INST-2", ApiKey = "totally-wrong-key" };

        // Act — should NOT throw, should return error tuple
        var result = await _authService.GenerateTokenAsync(request);

        // Assert
        Assert.Null(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal("UNAUTHORIZED", result.Error.Status);
        Assert.NotNull(result.Error.Timestamp);
    }

    [Fact]
    public async Task GenerateTokenAsync_WithWrongInstitutionId_Returns401WithNoException()
    {
        // Arrange — no institution seeded for "UNKNOWN-INST"
        var request = new TokenRequest { InstitutionId = "UNKNOWN-INST", ApiKey = "any-key" };

        // Act — should NOT throw, should return error tuple
        var result = await _authService.GenerateTokenAsync(request);

        // Assert
        Assert.Null(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal("UNAUTHORIZED", result.Error.Status);
        Assert.NotNull(result.Error.Timestamp);
    }

    [Fact]
    public async Task GenerateTokenAsync_InactiveInstitution_Returns401()
    {
        // Arrange — seed an inactive institution
        string plainApiKey = "valid-api-key";
        string hash = ComputeSha256Hash(plainApiKey);
        _repository.SeedInstitution("INST-INACTIVE", "Inactive Bank", hash, isActive: false);

        var request = new TokenRequest { InstitutionId = "INST-INACTIVE", ApiKey = plainApiKey };

        // Act
        var result = await _authService.GenerateTokenAsync(request);

        // Assert
        Assert.Null(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal("UNAUTHORIZED", result.Error.Status);
    }

    [Fact]
    public async Task RefreshTokenAsync_WithValidToken_ReturnsNewTokens()
    {
        // Arrange
        string plainToken = "some-refresh-token";
        string hash = ComputeSha256Hash(plainToken);
        _repository.SeedRefreshToken(new RefreshTokenRecord
        {
            InstitutionId = "INST-1",
            Token = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(1),
            IsRevoked = false,
            InstitutionIsActive = true
        });

        var request = new RefreshTokenRequest { RefreshToken = plainToken };

        // Act
        var result = await _authService.RefreshTokenAsync(request);

        // Assert
        Assert.Null(result.Error);
        Assert.NotNull(result.Success);
        Assert.NotEmpty(result.Success.AccessToken);
        Assert.NotEmpty(result.Success.RefreshToken);
    }

    [Fact]
    public async Task RefreshTokenAsync_WithExpiredToken_ReturnsError()
    {
        // Arrange
        string plainToken = "some-refresh-token";
        string hash = ComputeSha256Hash(plainToken);
        _repository.SeedRefreshToken(new RefreshTokenRecord
        {
            InstitutionId = "INST-1",
            Token = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(-1), // Expired
            IsRevoked = false,
            InstitutionIsActive = true
        });

        var request = new RefreshTokenRequest { RefreshToken = plainToken };

        // Act
        var result = await _authService.RefreshTokenAsync(request);

        // Assert
        Assert.Null(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal("UNAUTHORIZED", result.Error.Status);
    }
}
