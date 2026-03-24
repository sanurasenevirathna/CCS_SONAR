namespace CCS.PaymentAdvice.SP.Admin.Models;

public class RoleListItem
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? RoleDesc { get; set; }
    public bool IsActive { get; set; }
    public int FeatureCount { get; set; }
    public int UserCount { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

public class RoleDetailViewModel
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? RoleDesc { get; set; }
    public bool IsActive { get; set; }
    public List<FeatureItem> AssignedFeatures { get; set; } = new();
}

public class FeatureItem
{
    public int FeatureId { get; set; }
    public string FeatureName { get; set; } = string.Empty;
    public string FeatureCategory { get; set; } = string.Empty;
    public string? FeatureDesc { get; set; }
    public bool IsActive { get; set; }
}

public class RoleEditModel
{
    public int? RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? RoleDesc { get; set; }
    public bool IsActive { get; set; } = true;
    public List<int> FeatureIds { get; set; } = new();
}

public class UserFeatureItem
{
    public int FeatureId { get; set; }
    public string FeatureName { get; set; } = string.Empty;
    public string FeatureCategory { get; set; } = string.Empty;
}

public class RoleManagementPageViewModel
{
    public List<RoleListItem> Roles { get; set; } = new();
    public List<FeatureItem> AllFeatures { get; set; } = new();
}
