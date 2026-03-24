using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Policies")]
public class PoliciesController : Controller
{
    private readonly IPolicyAdminService _service;

    public PoliciesController(IPolicyAdminService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index(PolicySearchViewModel query)
    {
        var results = await _service.SearchAsync(query);
        return View(results);
    }

    public IActionResult Create()
    {
        return View(new CreatePolicyViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreatePolicyViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var (success, msg) = await _service.CreateAsync(model, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = msg;
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", msg);
        return View(model);
    }

    public async Task<IActionResult> Edit(string id)
    {
        var record = await _service.GetByIdAsync(id);
        if (record == null) return NotFound();

        return View(new EditPolicyViewModel
        {
            PolicyNumber = record.PolicyNumber,
            IsActive = record.IsActive,
            ContactNumber = record.ContactNumber
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, EditPolicyViewModel model)
    {
        if (id != model.PolicyNumber) return BadRequest();
        if (!ModelState.IsValid) return View(model);

        var (success, msg) = await _service.UpdateAsync(model, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = msg;
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", msg);
        return View(model);
    }
}
