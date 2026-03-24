using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Unit Management")]
public class UnitsController : Controller
{
    private readonly IUnitService _service;

    public UnitsController(IUnitService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index()
    {
        var model = new UnitManagementPageViewModel
        {
            Units = await _service.GetAllForManagementAsync()
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GetUnit(int id)
    {
        var item = await _service.GetByIdAsync(id);
        if (item == null)
            return Json(new { success = false, message = "Unit not found." });

        return Json(new
        {
            success  = true,
            unitId   = item.UnitId,
            unitName = item.UnitName,
            unitType = item.UnitType,
            isActive = item.IsActive
        });
    }

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] UnitEditModel model)
    {
        if (!ModelState.IsValid)
            return Json(new { success = false, message = "Unit name is required." });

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
