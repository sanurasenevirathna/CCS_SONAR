namespace CCS.PaymentAdvice.SP.Admin.Models;

public class SecuritySettingsViewModel
{
    public bool SecurityEnabled { get; set; } = true;
    public string? LastUpdatedBy { get; set; }
    public DateTime? LastUpdatedAtUtc { get; set; }
    public List<SecurityAuditEntry> RecentAudit { get; set; } = new();
}

public class SecurityAuditEntry
{
    public string OldValue { get; set; } = string.Empty;
    public string NewValue { get; set; } = string.Empty;
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; }
    public string? SourceIP { get; set; }
    public string? Reason { get; set; }
}
