using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class EmailDashboardViewModel
{
    public EmailTestRequestViewModel TestEmail { get; set; } = new();
    public List<EmailTemplateListItem> Templates { get; set; } = new();
    public List<EmailOutboxListItem> RecentOutbox { get; set; } = new();
    public List<EmailLogListItem> RecentLogs { get; set; } = new();
    public bool SimulationMode { get; set; }
    public bool QueueProcessorEnabled { get; set; }
}

public class EmailTestRequestViewModel
{
    [Required(ErrorMessage = "Recipient email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid recipient email address.")]
    [Display(Name = "To")]
    public string To { get; set; } = string.Empty;

    [Required(ErrorMessage = "Template is required.")]
    [Display(Name = "Template")]
    public string TemplateCode { get; set; } = "ADMIN_TEST_EMAIL";

    [Display(Name = "Note")]
    [StringLength(250)]
    public string? Note { get; set; }

    [Display(Name = "Token JSON")]
    public string? TokensJson { get; set; }

    [Display(Name = "Dispatch Immediately")]
    public bool DispatchNow { get; set; } = true;
}

public class EmailTemplateListItem
{
    public int TemplateId { get; set; }
    public string TemplateCode { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class EmailOutboxListItem
{
    public int EmailId { get; set; }
    public string TemplateCode { get; set; } = string.Empty;
    public string ToAddresses { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public int MaxRetry { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? NextAttemptUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? LastError { get; set; }
}

public class EmailLogListItem
{
    public int LogId { get; set; }
    public int EmailId { get; set; }
    public string LogStatus { get; set; } = string.Empty;
    public string? Details { get; set; }
    public int? AttemptNumber { get; set; }
    public DateTime LoggedAtUtc { get; set; }
    public string LoggedBy { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string ToAddresses { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string EmailStatus { get; set; } = string.Empty;
}
