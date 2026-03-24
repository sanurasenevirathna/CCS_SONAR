namespace CCS.PaymentAdvice.SP.Api.Logging;

public class TraceLogSettings
{
    public const string SectionName = "TraceLogging";

    public string BaseFolder { get; set; } = @"C:\Logs\CCS.PaymentAdvice.SP";
    public bool UseUtcDateFolders { get; set; } = true;
    public bool EnablePerTransactionFiles { get; set; } = true;
}
