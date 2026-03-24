using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class InstitutionAdminRecord
{
    public int Id { get; set; }
    
    [Display(Name = "Institution ID")]
    public string InstitutionId { get; set; } = string.Empty;
    
    public string Name { get; set; } = string.Empty;
    
    [Display(Name = "Active")]
    public bool IsActive { get; set; }
    
    [Display(Name = "API Key")]
    public string? ApiKey { get; set; }
    
    [Display(Name = "API Key Hash")]
    public string? ApiKeyHash { get; set; }
    
    [Display(Name = "Created At (UTC)")]
    public DateTime CreatedAtUtc { get; set; }
 
    public int TotalCount { get; set; }
}

public class InstitutionSearchViewModel
{
    public string? SearchTerm { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public List<InstitutionAdminRecord> Results { get; set; } = new();
    public int TotalPages => TotalRecords == 0 ? 1 : (int)Math.Ceiling((double)TotalRecords / PageSize);
    public int TotalRecords { get; set; }
}

public class CreateInstitutionViewModel
{
    [Required]
    [StringLength(20, MinimumLength = 3)]
    [RegularExpression(@"^INT-\d{3}$", ErrorMessage = "Institution ID must follow the pattern INT-XXX")]
    [Display(Name = "Institution ID (e.g. INT-001)")]
    public string InstitutionId { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Initialize as Active")]
    public bool IsActive { get; set; } = true;
}

public class EditInstitutionViewModel
{
    public string InstitutionId { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Active Status")]
    public bool IsActive { get; set; }
}

public class InstitutionDetailsViewModel
{
    public InstitutionAdminRecord Institution { get; set; } = new();
    public int ActiveRefreshTokens { get; set; }
    public List<PaymentAdviceAdminRecord> RecentPaymentAdvices { get; set; } = new();

    // Pagination for payment advices
    public int AdvicePage { get; set; } = 1;
    public int AdvicePageSize { get; set; } = 20;
    public int AdviceTotalRecords { get; set; }
    public int AdviceTotalPages => AdviceTotalRecords == 0 ? 1 : (int)Math.Ceiling((double)AdviceTotalRecords / AdvicePageSize);
}
