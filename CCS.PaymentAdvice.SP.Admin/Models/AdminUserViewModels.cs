using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace CCS.PaymentAdvice.SP.Admin.Models;

public class AdminUserRecord
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? EmpNo { get; set; }
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public int? UnitId { get; set; }
    public string? UnitName { get; set; }
    public int? DesignationId { get; set; }
    public string? DesignationName { get; set; }
    public int? RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime? LastLoginUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public int? CredentialId { get; set; }
    public bool HasCredential { get; set; }
    public bool CredentialIsActive { get; set; }
    public bool IsActivated { get; set; }
    public bool MustChangePassword { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public bool IsLocked { get; set; }
    public DateTime? PasswordChangedAtUtc { get; set; }
    public int TotalCount { get; set; }
}

public class AdminUserSearchViewModel
{
    public string? SearchTerm { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public List<AdminUserRecord> Results { get; set; } = new();
    public int TotalRecords { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalRecords / (double)PageSize);
}

public class RoleOptionItem
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}

public class UnitOptionItem
{
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public string UnitType { get; set; } = string.Empty;
}

public class DesignationOptionItem
{
    public int DesignationId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
}

public abstract class AdminUserRoleOptionsViewModel
{
    [ValidateNever]
    public List<RoleOptionItem> AvailableRoles { get; set; } = new();

    [ValidateNever]
    public List<UnitOptionItem> AvailableUnits { get; set; } = new();

    [ValidateNever]
    public List<DesignationOptionItem> AvailableDesignations { get; set; } = new();
}

public class CreateAdminUserViewModel : AdminUserRoleOptionsViewModel
{
    [Required(ErrorMessage = "Username (User ID) is required.")]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[a-zA-Z0-9_-]+$", ErrorMessage = "Letters, numbers, underscores and hyphens only.")]
    [Display(Name = "User ID")]
    public string Username { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Emp No")]
    public string? EmpNo { get; set; }

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(100)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(100)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Display name is required.")]
    [StringLength(150)]
    [Display(Name = "Display Name")]
    public string DisplayName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [StringLength(100)]
    [EmailAddress]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Department / Unit")]
    public int? UnitId { get; set; }

    [Display(Name = "Role")]
    [Range(1, int.MaxValue, ErrorMessage = "Role is required.")]
    public int RoleId { get; set; }

    [Display(Name = "Designation")]
    public int? DesignationId { get; set; }
}

public class EditAdminUserViewModel : AdminUserRoleOptionsViewModel
{
    [Required]
    public int Id { get; set; }

    [Display(Name = "User ID")]
    public string Username { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Emp No")]
    public string? EmpNo { get; set; }

    [StringLength(100)]
    [Display(Name = "First Name")]
    public string? FirstName { get; set; }

    [StringLength(100)]
    [Display(Name = "Last Name")]
    public string? LastName { get; set; }

    [StringLength(150)]
    [Display(Name = "Display Name")]
    public string? DisplayName { get; set; }

    [Required(ErrorMessage = "Email is required.")]
    [StringLength(100)]
    [EmailAddress]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Department / Unit")]
    public int? UnitId { get; set; }

    [Display(Name = "Role")]
    [Range(1, int.MaxValue, ErrorMessage = "Role is required.")]
    public int RoleId { get; set; }

    [Display(Name = "Designation")]
    public int? DesignationId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool HasCredential { get; set; }
    public bool CredentialIsActive { get; set; }
    public bool IsActivated { get; set; }
    public bool MustChangePassword { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public bool IsLocked { get; set; }
    public DateTime? PasswordChangedAtUtc { get; set; }
}
