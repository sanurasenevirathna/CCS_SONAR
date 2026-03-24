using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.Data.Models;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class PaymentAdviceServiceTests
{
    private readonly FakePaymentAdviceRepository _db;
    private readonly FakeSmsSender _smsSender;
    private readonly FakeTraceLogger _trace;
    private readonly PaymentAdviceService _service;

    public PaymentAdviceServiceTests()
    {
        var institutions = new List<InstitutionRecord>
        {
            new InstitutionRecord { InstitutionId = "INT-001", Name = "Commercial Bank", IsActive = true },
            new InstitutionRecord { InstitutionId = "INT-002", Name = "DFCC Bank", IsActive = true },
            new InstitutionRecord { InstitutionId = "INT-003", Name = "Inactive Bank", IsActive = false }
        };

        var policies = new List<PolicyRecord>
        {
            new PolicyRecord { PolicyNumber = "POL-88899900", IsActive = true, ContactNumber = "+94771234567" },
            new PolicyRecord { PolicyNumber = "POL-11122233", IsActive = false },
            new PolicyRecord { PolicyNumber = "POL-44455566", IsActive = true, ContactNumber = null },
            new PolicyRecord { PolicyNumber = "POL-77788899", IsActive = true, ContactNumber = "INVALID" }
        };

        _db = new FakePaymentAdviceRepository(institutions, policies);

        _smsSender = new FakeSmsSender();
        _trace = new FakeTraceLogger();

        var smsSettings = Options.Create(new SmsSettings
        {
            BaseUrl = "https://sms-test.example.com",
            ApiKey = "TEST-KEY",
            SenderId = "CCS",
            TimeoutSeconds = 5,
            CustomerAcknowledgementMessage = "Payment of {Amount} {Currency} for policy {PolicyNumber} received. Ref: {CcsRef}. Txn: {TxnRef} on {TxnDate}."
        });

        var logger = NullLogger<PaymentAdviceService>.Instance;

        _service = new PaymentAdviceService(_db, _smsSender, smsSettings, logger, _trace);
    }

    private static CreatePaymentAdviceRequest MakeRequest(
        string txnRef = "REF-TEST-001",
        string institutionId = "INT-001",
        string policyNumber = "POL-88899900",
        decimal amount = 12500.00m,
        string currency = "LKR",
        DateTimeOffset? txnDate = null)
    {
        return new CreatePaymentAdviceRequest
        {
            TxnRef = txnRef,
            InstitutionId = institutionId,
            PolicyNumber = policyNumber,
            Amount = amount,
            Currency = currency,
            TxnDate = txnDate ?? new DateTimeOffset(2025, 2, 3, 10, 0, 0, TimeSpan.Zero)
        };
    }

    // ── Test 1: Institution not found → REJECTED ──

    [Fact]
    public async Task CreateAsync_InstitutionNotFound_ReturnsRejected()
    {
        var request = MakeRequest(institutionId: "INT-999");

        var (success, error) = await _service.CreateAsync(request);

        Assert.Null(success);
        Assert.NotNull(error);
        Assert.Equal("REJECTED", error.Status);
        Assert.Contains("INT-999", error.Message);
        Assert.Contains("does not exist", error.Message);

        // Trace should record institution validation failure
        Assert.Equal("REJECTED", _trace.EndStatus);
        Assert.True(_trace.HasStep("INSTITUTION_VALIDATION"));
    }

    // ── Test 2: Institution inactive → REJECTED ──

    [Fact]
    public async Task CreateAsync_InstitutionInactive_ReturnsRejected()
    {
        var request = MakeRequest(institutionId: "INT-003");

        var (success, error) = await _service.CreateAsync(request);

        Assert.Null(success);
        Assert.NotNull(error);
        Assert.Equal("REJECTED", error.Status);
        Assert.Contains("not active", error.Message);
        Assert.Equal("REJECTED", _trace.EndStatus);
    }

    // ── Test 3: Policy not found → REJECTED ──

    [Fact]
    public async Task CreateAsync_PolicyNotFound_ReturnsRejected()
    {
        var request = MakeRequest(policyNumber: "POL-NONEXIST");

        var (success, error) = await _service.CreateAsync(request);

        Assert.Null(success);
        Assert.NotNull(error);
        Assert.Equal("REJECTED", error.Status);
        Assert.Contains("POL-NONEXIST", error.Message);
        Assert.Contains("does not exist", error.Message);

        Assert.True(_trace.HasStep("POLICY_VALIDATION"));
        Assert.Equal("REJECTED", _trace.EndStatus);
    }

    // ── Test 4: Policy inactive → REJECTED ──

    [Fact]
    public async Task CreateAsync_PolicyInactive_ReturnsRejected()
    {
        var request = MakeRequest(policyNumber: "POL-11122233");

        var (success, error) = await _service.CreateAsync(request);

        Assert.Null(success);
        Assert.NotNull(error);
        Assert.Equal("REJECTED", error.Status);
        Assert.Contains("not active", error.Message);
        Assert.Equal("REJECTED", _trace.EndStatus);
    }

    // ── Test 5: Happy path → ACCEPTED with SMS SENT ──

    [Fact]
    public async Task CreateAsync_HappyPath_ReturnsAcceptedWithSmsSent()
    {
        var request = MakeRequest();

        var (success, error) = await _service.CreateAsync(request);

        Assert.NotNull(success);
        Assert.Null(error);
        Assert.Equal("ACCEPTED", success.Status);
        Assert.StartsWith("CCS-ID-", success.CcsRef);
        Assert.Equal("Payment advice received successfully", success.Message);

        // Verify DB record
        var entity = await _db.GetByTxnRefAsync("REF-TEST-001", "INT-001");
        Assert.NotNull(entity);
        Assert.Equal("ACCEPTED", entity.Status);
        Assert.Equal(12500.00m, entity.Amount);
        Assert.Equal("LKR", entity.Currency);
        Assert.Equal("SENT", entity.SmsStatus);

        // Verify SMS was called
        Assert.Equal(1, _smsSender.CallCount);
        Assert.Equal("+94771234567", _smsSender.LastPhoneNumber);

        // Verify trace lifecycle
        Assert.Equal("REF-TEST-001", _trace.BegunTxnRef);
        Assert.Equal("ACCEPTED", _trace.EndStatus);
        Assert.True(_trace.HasStep("DB_INSERT"));
        Assert.True(_trace.HasStep("SMS_ATTEMPT"));
        Assert.True(_trace.HasStep("SMS_RESULT"));
    }

    // ── Test 6: Duplicate txn_ref → DUPLICATE ──

    [Fact]
    public async Task CreateAsync_DuplicateTxnRef_ReturnsDuplicate()
    {
        var request = MakeRequest(txnRef: "REF-DUP-001");

        // First call: should be ACCEPTED
        var (first, _) = await _service.CreateAsync(request);
        Assert.NotNull(first);
        Assert.Equal("ACCEPTED", first.Status);

        // Reset trace for second call
        var trace2 = new FakeTraceLogger();
        var smsSettings = Options.Create(new SmsSettings
        {
            BaseUrl = "https://sms-test.example.com",
            ApiKey = "TEST-KEY",
            SenderId = "CCS",
            TimeoutSeconds = 5,
            CustomerAcknowledgementMessage = "Payment of {Amount} {Currency} received."
        });
        var service2 = new PaymentAdviceService(_db, _smsSender, smsSettings,
            NullLogger<PaymentAdviceService>.Instance, trace2);

        // Second call: same txn_ref → DUPLICATE
        var (second, error2) = await service2.CreateAsync(request);

        Assert.NotNull(second);
        Assert.Null(error2);
        Assert.Equal("DUPLICATE", second.Status);
        Assert.Equal(first.CcsRef, second.CcsRef);
        Assert.Contains("already exists", second.Message);

        // SMS should NOT be re-sent (only 1 call total from first request)
        Assert.Equal(1, _smsSender.CallCount);

        Assert.Equal("DUPLICATE", trace2.EndStatus);
        Assert.True(trace2.HasStep("DUPLICATE_CHECK"));
        Assert.True(trace2.HasStep("SMS_DECISION")); // "SMS not re-sent for duplicate"
    }

    // ── Test 7: Policy with NULL ContactNumber → SMS NOT_REQUIRED ──

    [Fact]
    public async Task CreateAsync_PolicyWithNoContactNumber_SmsNotRequired()
    {
        var request = MakeRequest(
            txnRef: "REF-NOSMS-001",
            institutionId: "INT-002",
            policyNumber: "POL-44455566");

        var (success, error) = await _service.CreateAsync(request);

        Assert.NotNull(success);
        Assert.Null(error);
        Assert.Equal("ACCEPTED", success.Status);

        // SMS should NOT have been called
        Assert.Equal(0, _smsSender.CallCount);

        // DB should show NOT_REQUIRED
        var entity = await _db.GetByTxnRefAsync("REF-NOSMS-001", "INT-002");
        Assert.NotNull(entity);
        Assert.Equal("NOT_REQUIRED", entity.SmsStatus);

        Assert.True(_trace.HasStep("SMS_DECISION"));
        Assert.Contains("NOT_REQUIRED", _trace.GetMessage("SMS_DECISION")!);
    }

    // ── Test 8: Policy with invalid ContactNumber → SMS SKIPPED_INVALID_NUMBER ──

    [Fact]
    public async Task CreateAsync_PolicyWithInvalidContactNumber_SmsSkipped()
    {
        var request = MakeRequest(
            txnRef: "REF-BADPHONE-001",
            institutionId: "INT-001",
            policyNumber: "POL-77788899");

        var (success, error) = await _service.CreateAsync(request);

        Assert.NotNull(success);
        Assert.Null(error);
        Assert.Equal("ACCEPTED", success.Status);

        // SMS should NOT have been sent
        Assert.Equal(0, _smsSender.CallCount);

        // DB should show SKIPPED_INVALID_NUMBER
        var entity = await _db.GetByTxnRefAsync("REF-BADPHONE-001", "INT-001");
        Assert.NotNull(entity);
        Assert.Equal("SKIPPED_INVALID_NUMBER", entity.SmsStatus);

        Assert.True(_trace.HasStep("SMS_DECISION"));
        Assert.Contains("SKIPPED_INVALID_NUMBER", _trace.GetMessage("SMS_DECISION")!);
    }

    // ── Test 9: SMS gateway failure → status ACCEPTED, SMS FAILED ──

    [Fact]
    public async Task CreateAsync_SmsGatewayFails_ReturnsAcceptedWithSmsFailed()
    {
        _smsSender.ShouldSucceed = false;
        _smsSender.FailureReason = "Gateway timeout";

        var request = MakeRequest(txnRef: "REF-SMSFAIL-001");

        var (success, error) = await _service.CreateAsync(request);

        Assert.NotNull(success);
        Assert.Null(error);
        Assert.Equal("ACCEPTED", success.Status); // SMS failure does NOT block acceptance

        // SMS was attempted but failed
        Assert.Equal(1, _smsSender.CallCount);

        var entity = await _db.GetByTxnRefAsync("REF-SMSFAIL-001", "INT-001");
        Assert.NotNull(entity);
        Assert.Equal("FAILED", entity.SmsStatus);
        Assert.Contains("Gateway timeout", entity.SmsFailureReason);

        Assert.True(_trace.HasStep("SMS_RESULT"));
        Assert.Contains("FAILED", _trace.GetMessage("SMS_RESULT")!);
    }

    // ── Test 10: Amount with more than 2 decimal places → REJECTED ──

    [Fact]
    public async Task CreateAsync_AmountTooManyDecimals_ReturnsRejected()
    {
        var request = MakeRequest(txnRef: "REF-DECIMAL-001", amount: 12500.123m);

        var (success, error) = await _service.CreateAsync(request);

        Assert.Null(success);
        Assert.NotNull(error);
        Assert.Equal("REJECTED", error.Status);
        Assert.Contains("2 decimal places", error.Message);

        Assert.Equal("REJECTED", _trace.EndStatus);
        Assert.True(_trace.HasStep("VALIDATION_FAILED"));
    }

    // ── Test 11: GET by txn_ref → returns detail response ──

    [Fact]
    public async Task GetByTxnRefAsync_Exists_ReturnsDetail()
    {
        // First create a record
        var createRequest = MakeRequest(txnRef: "REF-GET-001");
        await _service.CreateAsync(createRequest);

        var (detail, error) = await _service.GetByTxnRefAsync("REF-GET-001", "INT-001");

        Assert.NotNull(detail);
        Assert.Null(error);
        Assert.Equal("REF-GET-001", detail.TxnRef);
        Assert.Equal("ACCEPTED", detail.Status);
        Assert.StartsWith("CCS-ID-", detail.CcsRef);
        Assert.Equal("INT-001", detail.Data.InstitutionId);
        Assert.Equal("POL-88899900", detail.Data.PolicyNumber);
        Assert.Equal("12500.00", detail.Data.Amount);
        Assert.Equal("LKR", detail.Data.Currency);
    }

    // ── Test 12: GET non-existing txn_ref → NOT_FOUND ──

    [Fact]
    public async Task GetByTxnRefAsync_NotFound_ReturnsNotFound()
    {
        var (detail, error) = await _service.GetByTxnRefAsync("REF-DOES-NOT-EXIST", "INT-001");

        Assert.Null(detail);
        Assert.NotNull(error);
        Assert.Equal("NOT_FOUND", error.Status);
        Assert.Contains("REF-DOES-NOT-EXIST", error.Message);
    }

    // ── Test 13: Duplicate with mismatched fields logs mismatch ──

    [Fact]
    public async Task CreateAsync_DuplicateWithMismatch_IndicatesMismatchInMessage()
    {
        // Create original
        var original = MakeRequest(txnRef: "REF-MISMATCH-001", amount: 5000m, currency: "LKR");
        await _service.CreateAsync(original);

        // Create duplicate with different amount + currency
        var trace2 = new FakeTraceLogger();
        var smsSettings = Options.Create(new SmsSettings
        {
            BaseUrl = "https://sms-test.example.com",
            ApiKey = "TEST-KEY",
            SenderId = "CCS",
            TimeoutSeconds = 5,
            CustomerAcknowledgementMessage = "Payment received."
        });
        var service2 = new PaymentAdviceService(_db, _smsSender, smsSettings,
            NullLogger<PaymentAdviceService>.Instance, trace2);

        var mismatch = MakeRequest(txnRef: "REF-MISMATCH-001", amount: 9999m, currency: "USD");
        var (result, error) = await service2.CreateAsync(mismatch);

        Assert.NotNull(result);
        Assert.Equal("DUPLICATE", result.Status);
        Assert.Contains("mismatched payload", result.Message);

        // Trace should record field mismatches
        Assert.True(trace2.HasStep("DUPLICATE_FIELD_MISMATCH"));
        Assert.True(trace2.HasStep("DUPLICATE_MISMATCH"));
    }
}
