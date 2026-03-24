using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Security Settings")]
public class SettingsController : Controller
{
    private readonly ISystemSettingsAdminService _service;

    public SettingsController(ISystemSettingsAdminService service)
    {
        _service = service;
    }

    public IActionResult Gateway()
    {
        TempData["ErrorMessage"] = "Gateway settings are deprecated. Runtime enforcement now uses only Security:Enabled.";
        return RedirectToAction(nameof(Security));
    }

    public async Task<IActionResult> Security()
    {
        var model = await _service.GetSecuritySettingsAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Security(bool securityEnabled, string? reason)
    {
        var sourceIP = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (success, message) = await _service.SetSecurityEnabledAsync(securityEnabled, User.GetActorName(), sourceIP, reason);

        if (success)
            TempData["SuccessMessage"] = message;
        else
            TempData["ErrorMessage"] = message;

        return RedirectToAction(nameof(Security));
    }
}
