using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CCS.PaymentAdvice.SP.Api.DTOs;

public class TokenRequest
{
    [JsonPropertyName("institution_id")]
    [Required(ErrorMessage = "institution_id is required.")]
    [MinLength(1, ErrorMessage = "institution_id must not be empty.")]
    public string InstitutionId { get; set; } = string.Empty;

    [JsonPropertyName("api_key")]
    [Required(ErrorMessage = "api_key is required.")]
    [MinLength(1, ErrorMessage = "api_key must not be empty.")]
    public string ApiKey { get; set; } = string.Empty;
}

public class RefreshTokenRequest
{
    [JsonPropertyName("refresh_token")]
    [Required(ErrorMessage = "refresh_token is required.")]
    [MinLength(1, ErrorMessage = "refresh_token must not be empty.")]
    public string RefreshToken { get; set; } = string.Empty;
}

public class TokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = "Bearer";

    [JsonPropertyName("institution_id")]
    public string InstitutionId { get; set; } = string.Empty;
}
