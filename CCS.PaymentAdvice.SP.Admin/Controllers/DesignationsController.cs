using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Designation Management")]
public class DesignationsController : Controller
{
    private readonly IDesignationService _service;

    public DesignationsController(IDesignationService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index()
    {
        var model = new DesignationManagementPageViewModel
        {
            Designations = await _service.GetAllForManagementAsync()
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GetDesignation(int id)
    {
        var item = await _service.GetByIdAsync(id);
        if (item == null)
            return Json(new { success = false, message = "Designation not found." });

        return Json(new
        {
            success         = true,
            designationId   = item.DesignationId,
            designationName = item.DesignationName,
            isActive        = item.IsActive
        });
    }

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] DesignationEditModel model)
    {
        if (!ModelState.IsValid)
            return Json(new { success = false, message = "Designation name is required." });

        var (success, message) = await _service.UpsertAsync(model, User.GetActorName());
        return Json(new { success, message });
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActive([FromBody] int id)
    {
        var (success, message) = await _service.ToggleActiveAsync(id, User.GetActorName());
        return Json(new { success, message });
    }
}
