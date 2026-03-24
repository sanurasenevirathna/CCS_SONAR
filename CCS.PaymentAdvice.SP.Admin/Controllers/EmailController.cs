using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Extensions;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Email Management")]
public class EmailController : Controller
{
    private readonly IEmailModuleService _emailService;

    public EmailController(IEmailModuleService emailService)
    {
        _emailService = emailService;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _emailService.GetDashboardAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QueueTest(EmailDashboardViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var dashboard = await _emailService.GetDashboardAsync();
            dashboard.TestEmail = model.TestEmail;
            return View("Index", dashboard);
        }

        var (success, message) = await _emailService.QueueTestEmailAsync(model.TestEmail, User.GetActorName());
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessQueueNow()
    {
        var result = await _emailService.ProcessPendingEmailsAsync(User.GetActorName(), 5);
        TempData["SuccessMessage"] = $"Queue processor handled {result.ProcessedCount} item(s) with {result.FailedCount} failure(s).";
        return RedirectToAction(nameof(Index));
    }
}
