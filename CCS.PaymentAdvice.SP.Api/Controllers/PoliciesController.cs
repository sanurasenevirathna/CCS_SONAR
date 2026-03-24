using Asp.Versioning;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Api.Controllers;

/// <summary>
/// Policy endpoints — versioned under /ccs/api/v1/policies.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("ccs/api/v{version:apiVersion}/policies")]
[Authorize]
public class PoliciesController : ControllerBase
{
    private readonly IPaymentAdviceService _service;
    private readonly ILogger<PoliciesController> _logger;

    public PoliciesController(IPaymentAdviceService service, ILogger<PoliciesController> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <summary>
    /// Validate if a policy exists and is active.
    /// </summary>
    /// <param name="policyNumber">The policy number to validate.</param>
    /// <response code="200">Returns the validation results of the policy.</response>
    [HttpGet("{policyNumber}/validate")]
    [ProducesResponseType(typeof(PolicyValidationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidatePolicy(string policyNumber)
    {
        if (string.IsNullOrWhiteSpace(policyNumber))
            return BadRequest(new ErrorResponse { Status = "REJECTED", Message = "Policy number cannot be empty." });

        _logger.LogInformation("GET /ccs/api/v1/policies/{PolicyNumber}/validate", policyNumber);

        var response = await _service.ValidatePolicyAsync(policyNumber);

        return Ok(response);
    }
}
