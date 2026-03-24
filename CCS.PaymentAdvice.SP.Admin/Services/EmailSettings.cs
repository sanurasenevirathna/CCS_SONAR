namespace CCS.PaymentAdvice.SP.Admin.Services;

public class EmailSettings
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; } = true;
    public bool ProcessQueue { get; set; } = true;
    public bool SimulationMode { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 30;
    public int MaxBatchSize { get; set; } = 5;
    public string FromAddress { get; set; } = "noreply@example.com";
    public string FromName { get; set; } = "CCS Payment Advice";
    public EmailSmtpSettings Smtp { get; set; } = new();
}

public class EmailSmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string PasswordEnvVar { get; set; } = "CCS_SMTP_PASSWORD";
}
