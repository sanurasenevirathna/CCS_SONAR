namespace CCS.PaymentAdvice.SP.Api.Data;

public class RefreshTokenRecord
{
    public int Id { get; set; }
    public string InstitutionId { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool InstitutionIsActive { get; set; }
}

public interface IAuthRepository
{
    Task<(bool IsValid, string Name)> ValidateApiKeyAsync(string institutionId, string apiKeyHash);
    Task<RefreshTokenRecord?> GetRefreshTokenAsync(string tokenHash);
    Task RevokeRefreshTokenAsync(string tokenHash);
    Task InsertRefreshTokenAsync(string institutionId, string tokenHash, DateTime expiresAtUtc);
}
