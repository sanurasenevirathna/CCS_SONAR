using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class PolicyAdminRecord
{
    [Display(Name = "Policy Number")]
    public string PolicyNumber { get; set; } = string.Empty;
    
    [Display(Name = "Active")]
    public bool IsActive { get; set; }
    
    [Display(Name = "Contact Number")]

    public string? ContactNumber { get; set; }
    
    public int TotalCount { get; set; }
}

public class PolicySearchViewModel
{
    public string? SearchTerm { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public List<PolicyAdminRecord> Results { get; set; } = new();
    public int TotalPages => TotalRecords == 0 ? 1 : (int)Math.Ceiling((double)TotalRecords / PageSize);
    public int TotalRecords { get; set; }
}

public class CreatePolicyViewModel
{
    [Required]
    [StringLength(20, MinimumLength = 3)]
    [Display(Name = "Policy Number (e.g. POL-123)")]
    public string PolicyNumber { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Contact Number")]
    [RegularExpression(@"^\+[1-9]\d{1,14}$", ErrorMessage = "Contact number must be in E.164 format (e.g. +94771234567).")]
    public string? ContactNumber { get; set; }
}

public class EditPolicyViewModel
{
    public string PolicyNumber { get; set; } = string.Empty;

    [Display(Name = "Active Status")]
    public bool IsActive { get; set; }

    [StringLength(20)]
    [Display(Name = "Contact Number")]
    [RegularExpression(@"^\+[1-9]\d{1,14}$", ErrorMessage = "Contact number must be in E.164 format (e.g. +94771234567).")]
    public string? ContactNumber { get; set; }
}
