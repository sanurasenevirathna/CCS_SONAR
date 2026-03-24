namespace CCS.PaymentAdvice.SP.Api.Settings;

public class ApiGatewaySettings
{
    public const string SectionName = "Security:ApiGateway";

    public string TrustedHeaderName { get; set; } = "X-Gateway-Auth";
    public string TrustedHeaderValue { get; set; } = string.Empty;
    public string InstitutionIdHeaderName { get; set; } = "X-Institution-Id";
}
