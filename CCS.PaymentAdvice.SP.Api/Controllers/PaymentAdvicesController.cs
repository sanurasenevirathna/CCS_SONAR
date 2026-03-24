using Asp.Versioning;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Middleware;
using CCS.PaymentAdvice.SP.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Api.Controllers;

/// <summary>
/// Payment Advice endpoints — versioned under /ccs/api/v1/payment-advices.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("ccs/api/v{version:apiVersion}/payment-advices")]
[Authorize]
public class PaymentAdvicesController : ControllerBase
{
    private readonly IPaymentAdviceService _service;
    private readonly ILogger<PaymentAdvicesController> _logger;

    public PaymentAdvicesController(IPaymentAdviceService service, ILogger<PaymentAdvicesController> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <summary>
    /// Submit a payment advice from an institution.
    /// </summary>
    /// <remarks>
    /// Validates institution_id (must exist, be active, and match INT-XXX format) and
    /// policy_number (must exist and be active).
    ///
    /// **Duplicate handling:** If the same txn_ref already exists, returns HTTP 200 with
    /// status "DUPLICATE" and the original ccs_ref. SMS is not re-sent. If the duplicate
    /// request has different payload values (amount, currency, etc.), a warning is logged
    /// and the message indicates the mismatch.
    ///
    /// **Possible status values in the response:**
    /// - **ACCEPTED** — new payment advice created successfully
    /// - **DUPLICATE** — txn_ref already exists; existing record returned
    /// - **REJECTED** — validation failure (returned as 400 Bad Request)
    /// </remarks>
    /// <response code="200">Payment advice accepted (ACCEPTED) or duplicate detected (DUPLICATE)</response>
    /// <response code="400">Validation failure — invalid input, institution not found/inactive, or policy not found/inactive</response>
    [HttpPost]
    [ProducesResponseType(typeof(PaymentAdviceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreatePaymentAdviceRequest request)
    {
        var securityEnabled = SecurityRuntimeContextMiddleware.ResolveSecurityEnabled(HttpContext);
        var claimInstitutionId = User.FindFirst("institution_id")?.Value ?? string.Empty;

        if (securityEnabled && !string.Equals(request.InstitutionId, claimInstitutionId, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "SECURITY VIOLATION: Cross-tenant data creation attempt intercepted. Token institution: '{TokenInst}', Payload institution: '{PayloadInst}', TxnRef: '{TxnRef}'",
                claimInstitutionId, request.InstitutionId, request.TxnRef);

            return StatusCode(StatusCodes.Status403Forbidden, new ErrorResponse
            {
                Status = "FORBIDDEN",
                Message = "You are not authorized to create records for the requested institution.",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        _logger.LogInformation(
            "POST /ccs/api/v1/payment-advices — institution '{InstitutionId}', txn_ref '{TxnRef}', policy '{PolicyNumber}'",
            request.InstitutionId, request.TxnRef, request.PolicyNumber);

        var (success, error) = await _service.CreateAsync(request);

        if (error != null)
            return BadRequest(error);

        return Ok(success);
    }

    /// <summary>
    /// Retrieve a payment advice by transaction reference.
    /// </summary>
    /// <remarks>
    /// Lookup is exact (case-sensitive) match on txn_ref.
    /// Returns the full payment advice data including SMS delivery status.
    ///
    /// **Possible status values in the response:**
    /// - **NOT_FOUND** — no payment advice exists for the given txn_ref (returned as 404)
    /// </remarks>
    /// <response code="200">Payment advice found</response>
    /// <response code="404">Transaction reference does not exist</response>
    [HttpGet("{txnRef}")]
    [ProducesResponseType(typeof(PaymentAdviceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByTxnRef(string txnRef)
    {
        var securityEnabled = SecurityRuntimeContextMiddleware.ResolveSecurityEnabled(HttpContext);
        var institutionId = securityEnabled
            ? User.FindFirst("institution_id")?.Value
            : null;

        _logger.LogInformation("GET /ccs/api/v1/payment-advices/{TxnRef} for Institution {InstitutionId}", txnRef, institutionId);

        var (success, error) = await _service.GetByTxnRefAsync(txnRef, institutionId);

        if (error != null)
            return NotFound(error);

        return Ok(success);
    }
}
