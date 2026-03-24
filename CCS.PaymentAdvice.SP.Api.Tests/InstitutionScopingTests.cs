using System.Security.Claims;
using CCS.PaymentAdvice.SP.Api.Controllers;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class InstitutionScopingTests
{
    private readonly Mock<IPaymentAdviceService> _mockService;
    private readonly PaymentAdvicesController _controller;

    public InstitutionScopingTests()
    {
        _mockService = new Mock<IPaymentAdviceService>();
        _controller = new PaymentAdvicesController(_mockService.Object, NullLogger<PaymentAdvicesController>.Instance);
    }

    private void SetControllerUserClaim(string institutionId)
    {
        var claims = new List<Claim>
        {
            new Claim("institution_id", institutionId)
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var claimsPrincipal = new ClaimsPrincipal(identity);

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = claimsPrincipal }
        };
    }

    [Fact]
    public async Task Create_WithMismatchedInstitutionId_Returns403Forbidden()
    {
        // Arrange
        var maliciousPayload = new CreatePaymentAdviceRequest
        {
            InstitutionId = "SPOOFED-ID", // User trying to submit on behalf of someone else
            TxnRef = "REF-TEST-001",
            PolicyNumber = "POL-123",
            Amount = 100,
            Currency = "LKR",
            TxnDate = DateTimeOffset.UtcNow
        };

        SetControllerUserClaim("REAL-INT-001");

        // Act
        var result = await _controller.Create(maliciousPayload) as ObjectResult;

        // Assert
        Assert.NotNull(result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        
        var errResponse = result.Value as ErrorResponse;
        Assert.NotNull(errResponse);
        Assert.Equal("FORBIDDEN", errResponse.Status);
        
        // Verify the service was NEVER called, protecting the backend
        _mockService.Verify(s => s.CreateAsync(It.IsAny<CreatePaymentAdviceRequest>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithMatchingInstitutionId_ProceedsWithService()
    {
        // Arrange
        var validPayload = new CreatePaymentAdviceRequest
        {
            InstitutionId = "REAL-INT-001",
            TxnRef = "REF-TEST-001",
            PolicyNumber = "POL-123",
            Amount = 100,
            Currency = "LKR",
            TxnDate = DateTimeOffset.UtcNow
        };

        SetControllerUserClaim("REAL-INT-001");

        _mockService
            .Setup(s => s.CreateAsync(It.IsAny<CreatePaymentAdviceRequest>()))
            .ReturnsAsync((new PaymentAdviceResponse { Status = "ACCEPTED" }, null));

        // Act
        var result = await _controller.Create(validPayload);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        _mockService.Verify(s => s.CreateAsync(It.Is<CreatePaymentAdviceRequest>(r => r.InstitutionId == "REAL-INT-001")), Times.Once);
    }

    [Fact]
    public async Task GetByTxnRef_RespectsInstitutionClaimScoping()
    {
        // Arrange
        string requestTxnRef = "REF-GET-123";
        SetControllerUserClaim("MAPPED-INT-002");

        _mockService
            .Setup(s => s.GetByTxnRefAsync(requestTxnRef, "MAPPED-INT-002"))
            .ReturnsAsync((new PaymentAdviceDetailResponse { TxnRef = requestTxnRef }, null));

        // Act
        var result = await _controller.GetByTxnRef(requestTxnRef);

        // Assert
        Assert.IsType<OkObjectResult>(result);

        // Verify the service was called with the correct scoped mapped ID
        _mockService.Verify(s => s.GetByTxnRefAsync(requestTxnRef, "MAPPED-INT-002"), Times.Once);
    }
}
