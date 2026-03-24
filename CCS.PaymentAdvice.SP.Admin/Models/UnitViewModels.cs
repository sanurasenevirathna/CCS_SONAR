using System.ComponentModel.DataAnnotations;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class UnitRecord
{
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public string UnitType { get; set; } = "DPT";
    public bool IsActive { get; set; }
    public string? AddedBy { get; set; }
    public DateTime AddedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public int UserCount { get; set; }

    public string UnitTypeLabel => UnitType switch { "BRN" => "Branch", _ => "Department" };
}

public class UnitEditModel
{
    public int? UnitId { get; set; }

    [Required, MaxLength(100)]
    [Display(Name = "Unit Name")]
    public string UnitName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Type")]
    public string UnitType { get; set; } = "DPT";

    public bool IsActive { get; set; } = true;
}

public class UnitManagementPageViewModel
{
    public List<UnitRecord> Units { get; set; } = new();
}
