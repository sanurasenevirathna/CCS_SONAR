using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class DesignationRecord
{
    public int DesignationId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string? AddedBy { get; set; }
    public DateTime AddedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public int UserCount { get; set; }
}

public class DesignationEditModel
{
    public int? DesignationId { get; set; }

    [Required, MaxLength(100)]
    [Display(Name = "Designation Name")]
    public string DesignationName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class DesignationManagementPageViewModel
{
    public List<DesignationRecord> Designations { get; set; } = new();
}
