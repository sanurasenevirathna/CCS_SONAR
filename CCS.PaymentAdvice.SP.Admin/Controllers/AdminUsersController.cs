using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("User Management")]
public class AdminUsersController : Controller
{
    private readonly IAdminUserService _service;
    private readonly IAdminCredentialService _credentialService;
    private readonly IRoleService _roleService;
    private readonly IUnitService _unitService;
    private readonly IDesignationService _designationService;
    private readonly ILogger<AdminUsersController> _logger;

    public AdminUsersController(
        IAdminUserService service,
        IAdminCredentialService credentialService,
        IRoleService roleService,
        IUnitService unitService,
        IDesignationService designationService,
        ILogger<AdminUsersController> logger)
    {
        _service = service;
        _credentialService = credentialService;
        _roleService = roleService;
        _unitService = unitService;
        _designationService = designationService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(AdminUserSearchViewModel query)
    {
        var model = await _service.SearchAsync(query);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await BuildCreateViewModelAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateAdminUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model);
            return View(model);
        }

        var actor = User.GetActorName();
        _logger.LogInformation("Admin user {Actor} is creating a new user: {TargetUser}", actor, model.Username);

        var (success, msg, userId) = await _service.CreateAsync(model, actor);

        if (success)
        {
            if (userId > 0)
            {
                var inviteResult = await _credentialService.SendInviteAsync(
                    userId,
                    BuildPortalBaseUrl(),
                    actor,
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString());

                TempData["SuccessMessage"] = inviteResult.Success
                    ? "Admin user created and activation invite sent."
                    : "Admin user created. Invite could not be sent automatically — use Send Invite from the list.";
            }
            else
            {
                TempData["SuccessMessage"] = "Admin user created. Use Send Invite to activate.";
            }

            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError(string.Empty, msg);
        await PopulateOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendInvite(int id)
    {
        var result = await _credentialService.SendInviteAsync(
            id,
            BuildPortalBaseUrl(),
            User.GetActorName(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        if (result.Success)
            TempData["SuccessMessage"] = result.Message;
        else
            TempData["ErrorMessage"] = result.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendReset(int id, string username)
    {
        var result = await _credentialService.RequestPasswordResetAsync(
            username,
            BuildPortalBaseUrl(),
            User.GetActorName(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        if (result.Success)
            TempData["SuccessMessage"] = result.Message;
        else
            TempData["ErrorMessage"] = result.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(int id)
    {
        var result = await _credentialService.UnlockAsync(id, User.GetActorName());

        if (result.Success)
            TempData["SuccessMessage"] = result.Message;
        else
            TempData["ErrorMessage"] = result.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _service.GetForEditAsync(id);
        if (model == null)
            return NotFound();

        await PopulateOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditAdminUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model);
            return View(model);
        }

        var (success, msg) = await _service.UpdateAsync(model, User.GetActorName());
        if (success)
        {
            TempData["SuccessMessage"] = "Admin user updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError(string.Empty, msg);
        await PopulateOptionsAsync(model);
        return View(model);
    }

    private async Task<CreateAdminUserViewModel> BuildCreateViewModelAsync()
    {
        var model = new CreateAdminUserViewModel();
        await PopulateOptionsAsync(model);
        return model;
    }

    private async Task PopulateOptionsAsync(AdminUserRoleOptionsViewModel model)
    {
        var roles = await _roleService.GetAllRolesAsync(activeOnly: true);
        model.AvailableRoles = roles.Select(r => new RoleOptionItem { RoleId = r.RoleId, RoleName = r.RoleName }).ToList();

        model.AvailableUnits = await _unitService.GetAllAsync(activeOnly: true);
        model.AvailableDesignations = await _designationService.GetAllAsync(activeOnly: true);
    }

    private string BuildPortalBaseUrl()
    {
        return $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
    }
}
