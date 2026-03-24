using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class AuditTrailRecord
{
    public int AuditId { get; set; }
    public string TableName { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string RecordKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string UserAd { get; set; } = string.Empty;
    public DateTime ActionDate { get; set; }
}

public class AuditLogSearchViewModel
{
    [Display(Name = "Table")]
    public string TableName { get; set; } = "AdminUsers";

    [Display(Name = "Record Key")]
    public string? RecordKey { get; set; }

    [Display(Name = "Action")]
    public string? ActionType { get; set; }

    [Display(Name = "User")]
    public string? UserAd { get; set; }

    [Display(Name = "Search Text")]
    public string? SearchText { get; set; }

    [Display(Name = "From")]
    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; } = DateTime.UtcNow.Date.AddDays(-7);

    [Display(Name = "To")]
    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; } = DateTime.UtcNow.Date;

    [Display(Name = "Top")]
    [Range(1, 5000)]
    public int Top { get; set; } = 250;

    public List<AuditTrailRecord> Results { get; set; } = new();
}
