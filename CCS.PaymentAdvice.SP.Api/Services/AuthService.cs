using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CCS.PaymentAdvice.SP.Api.Services;

public class AuthService : IAuthService
{
    private readonly JwtSettings _jwtSettings;
    private readonly IAuthRepository _authRepository;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IOptions<JwtSettings> jwtSettings, IAuthRepository authRepository, ILogger<AuthService> logger)
    {
        _jwtSettings = jwtSettings.Value;
        _authRepository = authRepository;
        _logger = logger;
    }

    public async Task<(TokenResponse? Success, ErrorResponse? Error)> GenerateTokenAsync(TokenRequest request)
    {
        var apiKeyHash = ComputeSha256Hash(request.ApiKey);

        var (isValid, name) = await _authRepository.ValidateApiKeyAsync(request.InstitutionId, apiKeyHash);

        if (!isValid)
        {
            _logger.LogWarning("Invalid authentication attempt for institution '{InstitutionId}'", request.InstitutionId);
            return (null, new ErrorResponse
            {
                Status = "UNAUTHORIZED",
                Message = "Invalid Institution ID or API Key, or institution is inactive.",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        return await CreateTokenResponseAsync(request.InstitutionId, name);
    }

    public async Task<(TokenResponse? Success, ErrorResponse? Error)> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var tokenHash = ComputeSha256Hash(request.RefreshToken);

        var tokenRecord = await _authRepository.GetRefreshTokenAsync(tokenHash);

        if (tokenRecord == null)
        {
            return (null, new ErrorResponse
            {
                Status = "UNAUTHORIZED",
                Message = "Invalid refresh token.",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        if (!tokenRecord.InstitutionIsActive)
        {
            return (null, new ErrorResponse
            {
                Status = "UNAUTHORIZED",
                Message = "Institution is inactive.",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        if (tokenRecord.IsRevoked || tokenRecord.ExpiresAtUtc < DateTime.UtcNow)
        {
            return (null, new ErrorResponse
            {
                Status = "UNAUTHORIZED",
                Message = "Refresh token expired or revoked.",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        // Revoke the old token (token rotation)
        await _authRepository.RevokeRefreshTokenAsync(tokenHash);

        return await CreateTokenResponseAsync(tokenRecord.InstitutionId, "Institution Name");
    }

    private async Task<(TokenResponse, ErrorResponse?)> CreateTokenResponseAsync(string institutionId, string name)
    {
        var accessToken = GenerateJwtToken(institutionId, name);
        var refreshToken = GenerateRefreshToken();
        var refreshHash = ComputeSha256Hash(refreshToken);
        var refreshExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);

        await _authRepository.InsertRefreshTokenAsync(institutionId, refreshHash, refreshExpiry);

        return (new TokenResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = _jwtSettings.TokenExpirationMinutes * 60,
            InstitutionId = institutionId
        }, null);
    }

    private string GenerateJwtToken(string institutionId, string name)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, institutionId),
            new Claim("institution_id", institutionId),
            new Claim("name", name),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.TokenExpirationMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string GenerateRefreshToken()
    {
        var randomNumber = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return Convert.ToBase64String(randomNumber);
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
}
