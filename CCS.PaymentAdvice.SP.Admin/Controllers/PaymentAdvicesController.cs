using CCS.PaymentAdvice.SP.Admin.Authorization;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[Authorize]
[FeatureAuthorize("Payment Advices")]
public class PaymentAdvicesController : Controller
{
    private readonly IPaymentAdvicesAdminService _service;

    public PaymentAdvicesController(IPaymentAdvicesAdminService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index(PaymentAdviceSearchViewModel query)
    {
        var result = await _service.SearchAsync(query);
        return View(result);
    }

    public async Task<IActionResult> Details(string id)
    {
        if (string.IsNullOrEmpty(id)) return BadRequest();

        var record = await _service.GetDetailAsync(id);
        if (record == null) return NotFound();

        return View(record);
    }
}
