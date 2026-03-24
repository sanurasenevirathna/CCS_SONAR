using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Role Management")]
public class RolesController : Controller
{
    private readonly IRoleService _roleService;

    public RolesController(IRoleService roleService)
    {
        _roleService = roleService;
    }

    public async Task<IActionResult> Index()
    {
        var model = new RoleManagementPageViewModel
        {
            Roles = await _roleService.GetAllRolesAsync(),
            AllFeatures = await _roleService.GetAllFeaturesAsync()
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GetRole(int roleId)
    {
        var role = await _roleService.GetRoleByIdAsync(roleId);
        if (role == null)
            return Json(new { success = false, message = "Role not found." });

        return Json(new
        {
            success = true,
            roleId = role.RoleId,
            roleName = role.RoleName,
            roleDesc = role.RoleDesc,
            isActive = role.IsActive,
            featureIds = role.AssignedFeatures.Select(f => f.FeatureId).ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] RoleEditModel model)
    {
        if (string.IsNullOrWhiteSpace(model.RoleName))
            return Json(new { success = false, message = "Role name is required." });

        if (model.FeatureIds.Count == 0)
            return Json(new { success = false, message = "Select at least one feature." });

        var (success, message) = await _roleService.UpsertRoleAsync(model, User.GetActorName());
        return Json(new { success, message });
    }
}
