using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Audit Logs")]
public class AuditLogsController : Controller
{
    private readonly IAuditLogService _service;

    public AuditLogsController(IAuditLogService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index(AuditLogSearchViewModel query)
    {
        var model = await _service.SearchAsync(query);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Get([FromBody] AuditLogSearchViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.TableName))
            return Json(new { status = "error", message = "Table name is required." });

        var results = await _service.GetAsync(model);
        return Json(results);
    }
}
