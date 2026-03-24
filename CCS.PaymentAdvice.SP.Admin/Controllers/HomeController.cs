using System.Diagnostics;
using CCS.PaymentAdvice.SP.Admin.Authorization;
using Microsoft.AspNetCore.Mvc;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using CCS.PaymentAdvice.SP.Admin.Services;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly IDashboardService _dashboardService;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IDashboardService dashboardService, ILogger<HomeController> logger)
    {
        _dashboardService = dashboardService;
        _logger = logger;
    }

    [FeatureAuthorize("Dashboard")]
    public async Task<IActionResult> Index()
    {
        var stats = await _dashboardService.GetDashboardStatsAsync();
        return View(stats);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
