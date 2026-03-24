using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Institutions")]
public class InstitutionsController : Controller
{
    private readonly IInstitutionAdminService _service;

    public InstitutionsController(IInstitutionAdminService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index(InstitutionSearchViewModel query)
    {
        var results = await _service.SearchAsync(query);
        return View(results);
    }

    public IActionResult Create()
    {
        return View(new CreateInstitutionViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateInstitutionViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var (success, key, msg) = await _service.CreateAsync(model, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = $"Institution created successfully. The API Key is: {key} (Please save it securely; it will not be shown again.)";
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", msg);
        return View(model);
    }

    public async Task<IActionResult> Edit(string id)
    {
        var record = await _service.GetByIdAsync(id);
        if (record == null) return NotFound();

        return View(new EditInstitutionViewModel
        {
            InstitutionId = record.InstitutionId,
            Name = record.Name,
            IsActive = record.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, EditInstitutionViewModel model)
    {
        if (id != model.InstitutionId) return BadRequest();
        if (!ModelState.IsValid) return View(model);

        var (success, msg) = await _service.UpdateAsync(model, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = "Institution updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", msg);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateKey(string id)
    {
        var (success, key, msg) = await _service.RegenerateApiKeyAsync(id, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = $"API Key regenerated. The new API Key is: {key} (Please save it securely; it will not be shown again.)";
        }
        else
        {
            TempData["ErrorMessage"] = $"Failed to regenerate key: {msg}";
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Details(string id, [FromQuery] int advicePage, [FromQuery] int advicePageSize, [FromServices] IPaymentAdvicesAdminService _adviceService)
    {
        if (string.IsNullOrEmpty(id)) return BadRequest();

        var inst = await _service.GetByIdAsync(id);
        if (inst == null) return NotFound();

        if (advicePage < 1) advicePage = 1;
        if (advicePageSize < 1) advicePageSize = 20;

        int tokenCount = await _service.GetActiveRefreshTokenCountAsync(id);

        var adviceQuery = new PaymentAdviceSearchViewModel
        {
            InstitutionId = id,
            Page = advicePage,
            PageSize = advicePageSize
        };
        adviceQuery = await _adviceService.SearchAsync(adviceQuery);

        var vm = new InstitutionDetailsViewModel
        {
            Institution = inst,
            ActiveRefreshTokens = tokenCount,
            RecentPaymentAdvices = adviceQuery.Results.ToList(),
            AdvicePage = advicePage,
            AdvicePageSize = advicePageSize,
            AdviceTotalRecords = adviceQuery.TotalRecords
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeTokens(string id)
    {
        if (string.IsNullOrEmpty(id)) return BadRequest();

        var (success, msg) = await _service.RevokeAllRefreshTokensAsync(id, User.GetActorName());
        
        if (success)
            TempData["SuccessMessage"] = msg;
        else
            TempData["ErrorMessage"] = msg;

        return RedirectToAction(nameof(Details), new { id });
    }
}
