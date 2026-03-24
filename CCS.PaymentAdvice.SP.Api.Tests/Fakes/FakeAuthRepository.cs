using CCS.PaymentAdvice.SP.Api.Data;

namespace CCS.PaymentAdvice.SP.Api.Tests.Fakes;

public class FakeAuthRepository : IAuthRepository
{
    private readonly Dictionary<string, (string Name, string Hash, bool IsActive)> _validInstitutions = new();
    private readonly List<RefreshTokenRecord> _refreshTokens = new();

    public void SeedInstitution(string institutionId, string name, string hash, bool isActive = true)
    {
        _validInstitutions[institutionId] = (name, hash, isActive);
    }

    public void SeedRefreshToken(RefreshTokenRecord record)
    {
        _refreshTokens.Add(record);
    }

    public Task<(bool IsValid, string Name)> ValidateApiKeyAsync(string institutionId, string apiKeyHash)
    {
        if (_validInstitutions.TryGetValue(institutionId, out var details)
            && details.Hash == apiKeyHash
            && details.IsActive)
        {
            return Task.FromResult((true, details.Name));
        }

        return Task.FromResult((false, string.Empty));
    }

    public Task<RefreshTokenRecord?> GetRefreshTokenAsync(string tokenHash)
    {
        var match = _refreshTokens.FirstOrDefault(rt => rt.Token == tokenHash);
        return Task.FromResult(match);
    }

    public Task RevokeRefreshTokenAsync(string tokenHash)
    {
        var match = _refreshTokens.FirstOrDefault(rt => rt.Token == tokenHash);
        if (match != null)
        {
            match.IsRevoked = true;
        }
        return Task.CompletedTask;
    }

    public Task InsertRefreshTokenAsync(string institutionId, string tokenHash, DateTime expiresAtUtc)
    {
        _refreshTokens.Add(new RefreshTokenRecord
        {
            Id = _refreshTokens.Count + 1,
            InstitutionId = institutionId,
            Token = tokenHash,
            ExpiresAtUtc = expiresAtUtc,
            IsRevoked = false,
            InstitutionIsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });

        return Task.CompletedTask;
    }
}
