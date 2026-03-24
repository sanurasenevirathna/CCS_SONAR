using System.Diagnostics;
using System.Text.RegularExpressions;
using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Logging;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Api.Services;

public class PaymentAdviceService : IPaymentAdviceService
{
    private readonly IPaymentAdviceRepository _repo;
    private readonly ISmsSender _smsSender;
    private readonly SmsSettings _smsSettings;
    private readonly ILogger<PaymentAdviceService> _logger;
    private readonly IPaymentAdviceTraceLogger _trace;

    // Basic E.164-ish check: starts with + followed by 7-15 digits
    private static readonly Regex PhoneRegex = new(@"^\+\d{7,15}$", RegexOptions.Compiled);

    public PaymentAdviceService(
        IPaymentAdviceRepository repo,
        ISmsSender smsSender,
        IOptions<SmsSettings> smsSettings,
        ILogger<PaymentAdviceService> logger,
        IPaymentAdviceTraceLogger trace)
    {
        _repo = repo;
        _smsSender = smsSender;
        _smsSettings = smsSettings.Value;
        _logger = logger;
        _trace = trace;
    }

    public async Task<(PaymentAdviceResponse? Success, ErrorResponse? Error)> CreateAsync(CreatePaymentAdviceRequest request)
    {
        var sw = Stopwatch.StartNew();
        _trace.Begin(request.TxnRef, request.PolicyNumber, request.InstitutionId);
        _trace.Write("REQUEST_DETAILS", $"amount={request.Amount}, currency={request.Currency}, txn_date={request.TxnDate:yyyy-MM-ddTHH:mm:ssZ}");

        try
        {
            // ── Validate amount has at most 2 decimal places ──
            if (request.Amount != Math.Round(request.Amount, 2))
            {
                _logger.LogWarning("Amount '{Amount}' has more than 2 decimal places for txn_ref '{TxnRef}'", request.Amount, request.TxnRef);
                _trace.Write("VALIDATION_FAILED", "amount has more than 2 decimal places");
                var err = MakeError("REJECTED", "amount must have at most 2 decimal places.");
                _trace.End("REJECTED", null, sw.ElapsedMilliseconds);
                return (null, err);
            }

            _trace.Write("VALIDATION", "amount decimal places OK");

            // ── Convert txn_date to UTC ──
            var txnDateUtc = request.TxnDate.UtcDateTime;
            _trace.Write("VALIDATION", $"txn_date normalized to UTC: {txnDateUtc:yyyy-MM-ddTHH:mm:ssZ}");

            // ── Duplicate check: if txn_ref already exists, return DUPLICATE ──
            var existing = await _repo.GetByTxnRefAsync(request.TxnRef, request.InstitutionId);

            if (existing != null)
            {
                _trace.Write("DUPLICATE_CHECK", $"txn_ref already exists — stored ccs_ref={existing.CcsRef}, stored_at={existing.ReceivedAtUtc:yyyy-MM-ddTHH:mm:ssZ}");

                var hasMismatch = LogDuplicateMismatches(request, existing, txnDateUtc);
                if (hasMismatch)
                    _trace.Write("DUPLICATE_MISMATCH", "request payload differs from stored record — existing record preserved");

                var message = hasMismatch
                    ? $"Payment advice with txn_ref '{request.TxnRef}' already exists. Duplicate received with mismatched payload; existing record preserved."
                    : $"Payment advice with txn_ref '{request.TxnRef}' already exists.";

                _logger.LogInformation("Duplicate txn_ref '{TxnRef}' — returning existing CcsRef '{CcsRef}' (SMS not re-sent)", request.TxnRef, existing.CcsRef);
                _trace.Write("SMS_DECISION", "SMS not re-sent for duplicate");
                _trace.End("DUPLICATE", existing.CcsRef, sw.ElapsedMilliseconds);

                return (new PaymentAdviceResponse
                {
                    Status = "DUPLICATE",
                    Message = message,
                    CcsRef = existing.CcsRef,
                    Timestamp = existing.ReceivedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                }, null);
            }

            _trace.Write("DUPLICATE_CHECK", "no existing record — proceeding with validation");

            // ── Validate institution exists and is active ──
            var institution = await _repo.GetInstitutionAsync(request.InstitutionId);

            if (institution == null)
            {
                _logger.LogWarning("Institution not found: '{InstitutionId}' for txn_ref '{TxnRef}'", request.InstitutionId, request.TxnRef);
                _trace.Write("INSTITUTION_VALIDATION", $"FAILED — institution '{request.InstitutionId}' does not exist");
                var err = MakeError("REJECTED", $"Institution '{request.InstitutionId}' does not exist.");
                _trace.End("REJECTED", null, sw.ElapsedMilliseconds);
                return (null, err);
            }

            if (!institution.IsActive)
            {
                _logger.LogWarning("Inactive institution: '{InstitutionId}' for txn_ref '{TxnRef}'", request.InstitutionId, request.TxnRef);
                _trace.Write("INSTITUTION_VALIDATION", $"FAILED — institution '{request.InstitutionId}' is not active");
                var err = MakeError("REJECTED", $"Institution '{request.InstitutionId}' is not active.");
                _trace.End("REJECTED", null, sw.ElapsedMilliseconds);
                return (null, err);
            }

            _trace.Write("INSTITUTION_VALIDATION", $"OK — '{request.InstitutionId}' ({institution.Name}) is active");

            // ── Validate policy exists and is active ──
            var policy = await _repo.GetPolicyAsync(request.PolicyNumber);

            if (policy == null)
            {
                _logger.LogWarning("Policy not found: '{PolicyNumber}' for txn_ref '{TxnRef}'", request.PolicyNumber, request.TxnRef);
                _trace.Write("POLICY_VALIDATION", $"FAILED — policy '{PaymentAdviceTraceLogger.MaskPolicyNumber(request.PolicyNumber)}' does not exist");
                var err = MakeError("REJECTED", $"Policy '{request.PolicyNumber}' does not exist.");
                _trace.End("REJECTED", null, sw.ElapsedMilliseconds);
                return (null, err);
            }

            if (!policy.IsActive)
            {
                _logger.LogWarning("Inactive policy: '{PolicyNumber}' for txn_ref '{TxnRef}'", request.PolicyNumber, request.TxnRef);
                _trace.Write("POLICY_VALIDATION", $"FAILED — policy '{PaymentAdviceTraceLogger.MaskPolicyNumber(request.PolicyNumber)}' is not active");
                var err = MakeError("REJECTED", $"Policy '{request.PolicyNumber}' is not active.");
                _trace.End("REJECTED", null, sw.ElapsedMilliseconds);
                return (null, err);
            }

            _trace.Write("POLICY_VALIDATION", $"OK — policy '{PaymentAdviceTraceLogger.MaskPolicyNumber(request.PolicyNumber)}' is active");

            // ── Generate CCS reference and persist via SP ──
            var ccsRef = GenerateBankingCcsRef();
            var nowUtc = DateTime.UtcNow;
            int newId;

            try
            {
                newId = await _repo.InsertPaymentAdviceAsync(new InsertPaymentAdviceParams
                {
                    InstitutionId = request.InstitutionId,
                    PolicyNumber = request.PolicyNumber,
                    Amount = request.Amount,
                    Currency = request.Currency,
                    TxnRef = request.TxnRef,
                    TxnDateUtc = txnDateUtc,
                    Status = "ACCEPTED",
                    CcsRef = ccsRef,
                    ReceivedAtUtc = nowUtc
                });
                _trace.Write("DB_INSERT", $"record persisted — ccs_ref={ccsRef}, id={newId}");
            }
            catch (SqlExceptionHelper.DuplicateTxnRefException)
            {
                // Identified via SP output status code = 1
                _logger.LogWarning("Concurrent duplicate txn_ref '{TxnRef}' detected via SP check — fetching existing record", request.TxnRef);
                _trace.Write("DB_INSERT", "concurrent duplicate detected via SP output flag — fetching existing record");

                var raceExisting = await _repo.GetByTxnRefAsync(request.TxnRef, request.InstitutionId);
                var raceCcsRef = raceExisting?.CcsRef ?? ccsRef;
                var raceTimestamp = raceExisting?.ReceivedAtUtc ?? nowUtc;

                _trace.End("DUPLICATE", raceCcsRef, sw.ElapsedMilliseconds);

                return (new PaymentAdviceResponse
                {
                    Status = "DUPLICATE",
                    Message = $"Payment advice with txn_ref '{request.TxnRef}' already exists.",
                    CcsRef = raceCcsRef,
                    Timestamp = raceTimestamp.ToString("yyyy-MM-ddTHH:mm:ssZ")
                }, null);
            }

            _logger.LogInformation(
                "Payment advice created: TxnRef '{TxnRef}', CcsRef '{CcsRef}', Institution '{InstitutionId}'",
                request.TxnRef, ccsRef, request.InstitutionId);

            // ── SMS: attempt after successful persistence ──
            await TrySendSmsAsync(newId, request.TxnRef, ccsRef, policy.ContactNumber, policy.PolicyNumber, request);

            _trace.End("ACCEPTED", ccsRef, sw.ElapsedMilliseconds);

            return (new PaymentAdviceResponse
            {
                Status = "ACCEPTED",
                Message = "Payment advice received successfully",
                CcsRef = ccsRef,
                Timestamp = nowUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
            }, null);
        }
        catch (Exception ex)
        {
            _trace.Error(ex, $"Unhandled exception processing txn_ref '{request.TxnRef}'");
            _trace.End("ERROR", null, sw.ElapsedMilliseconds);
            throw; // let GlobalExceptionHandler handle it
        }
    }

    public async Task<(PaymentAdviceDetailResponse? Success, ErrorResponse? Error)> GetByTxnRefAsync(string txnRef, string? institutionId)
    {
        var record = await _repo.GetByTxnRefAsync(txnRef, institutionId);

        if (record == null)
        {
            _logger.LogInformation("Payment advice not found or unauthorized access attempt for txn_ref '{TxnRef}' by institution '{InstitutionId}'", txnRef, institutionId);
            return (null, MakeError("NOT_FOUND", $"Transaction reference {txnRef} does not exist."));
        }

        return (new PaymentAdviceDetailResponse
        {
            TxnRef = record.TxnRef,
            Status = record.Status,
            ReceivedAt = record.ReceivedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            CcsRef = record.CcsRef,
            Data = new PaymentAdviceData
            {
                InstitutionId = record.InstitutionId ?? string.Empty,
                PolicyNumber = record.PolicyNumber,
                Amount = record.Amount.ToString("F2"),
                Currency = record.Currency
            },
            SmsStatus = record.SmsStatus,
            SmsSentAt = record.SmsSentAtUtc?.ToString("yyyy-MM-ddTHH:mm:ssZ")
        }, null);
    }

    public async Task<PolicyValidationResponse> ValidatePolicyAsync(string policyNumber)
    {
        var policy = await _repo.GetPolicyAsync(policyNumber);

        if (policy == null)
        {
            _logger.LogInformation("Policy validation failed: '{PolicyNumber}' not found", policyNumber);
            return new PolicyValidationResponse
            {
                PolicyNumber = policyNumber,
                IsValid = false,
                IsActive = false,
                Message = "Policy does not exist."
            };
        }

        _logger.LogInformation("Policy validation success: '{PolicyNumber}' (IsActive: {IsActive})", policyNumber, policy.IsActive);
        
        return new PolicyValidationResponse
        {
            PolicyNumber = policy.PolicyNumber,
            IsValid = true,
            IsActive = policy.IsActive,
            Message = policy.IsActive ? "Policy is valid and active." : "Policy exists but is inactive."
        };
    }

    // ── SMS helper ──

    private async Task TrySendSmsAsync(int paymentAdviceId, string txnRef, string ccsRef,
        string? contactNumber, string policyNumber, CreatePaymentAdviceRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(contactNumber))
            {
                _logger.LogInformation("No contact number for policy '{PolicyNumber}' — SMS not required for TxnRef '{TxnRef}'",
                    policyNumber, txnRef);
                _trace.Write("SMS_DECISION", "no contact number on policy — SMS NOT_REQUIRED");
                await _repo.UpdateSmsFieldsAsync(paymentAdviceId, "NOT_REQUIRED", attemptedAt: null, sentAt: null, failureReason: null);
                return;
            }

            var maskedPhone = PaymentAdviceTraceLogger.MaskPhoneNumber(contactNumber);

            if (!PhoneRegex.IsMatch(contactNumber))
            {
                _logger.LogWarning("Invalid contact number format {MaskedPhone} for policy '{PolicyNumber}' — SMS skipped for TxnRef '{TxnRef}'",
                    maskedPhone, policyNumber, txnRef);
                _trace.Write("SMS_DECISION", $"invalid phone format ({maskedPhone}) — SMS SKIPPED_INVALID_NUMBER");
                await _repo.UpdateSmsFieldsAsync(paymentAdviceId, "SKIPPED_INVALID_NUMBER",
                    attemptedAt: DateTime.UtcNow, sentAt: null,
                    failureReason: $"Invalid phone format: {maskedPhone}");
                return;
            }

            _trace.Write("SMS_ATTEMPT", $"sending SMS to {maskedPhone}");

            var message = BuildSmsMessage(request, ccsRef);
            var attemptedAt = DateTime.UtcNow;
            var (success, failureReason) = await _smsSender.SendAsync(contactNumber, message);

            if (success)
            {
                var sentAt = DateTime.UtcNow;
                _logger.LogInformation("SMS sent for TxnRef '{TxnRef}', CcsRef '{CcsRef}'", txnRef, ccsRef);
                _trace.Write("SMS_RESULT", "SENT successfully");
                await _repo.UpdateSmsFieldsAsync(paymentAdviceId, "SENT", attemptedAt, sentAt, failureReason: null);
            }
            else
            {
                _logger.LogWarning("SMS failed for TxnRef '{TxnRef}': {FailureReason}", txnRef, failureReason);
                _trace.Write("SMS_RESULT", $"FAILED — {failureReason}");
                await _repo.UpdateSmsFieldsAsync(paymentAdviceId, "FAILED", attemptedAt, sentAt: null, failureReason);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in SMS flow for TxnRef '{TxnRef}'", txnRef);
            _trace.Write("SMS_ERROR", $"unexpected error: {ex.GetType().Name}: {ex.Message}");
            try
            {
                var msg = $"Internal error: {ex.Message}";
                await _repo.UpdateSmsFieldsAsync(paymentAdviceId, "FAILED",
                    attemptedAt: DateTime.UtcNow, sentAt: null,
                    failureReason: msg.Length > 500 ? msg[..500] : msg);
            }
            catch (Exception innerEx)
            {
                _logger.LogError(innerEx, "Failed to persist SMS failure status for TxnRef '{TxnRef}'", txnRef);
            }
        }
    }

    private string BuildSmsMessage(CreatePaymentAdviceRequest request, string ccsRef)
    {
        return _smsSettings.CustomerAcknowledgementMessage
            .Replace("{PolicyNumber}", request.PolicyNumber)
            .Replace("{Amount}", request.Amount.ToString("F2"))
            .Replace("{Currency}", request.Currency)
            .Replace("{CcsRef}", ccsRef)
            .Replace("{TxnRef}", request.TxnRef)
            .Replace("{TxnDate}", request.TxnDate.ToString("yyyy-MM-dd"));
    }

    private bool LogDuplicateMismatches(CreatePaymentAdviceRequest request, Data.Models.PaymentAdviceRecord stored, DateTime requestTxnDateUtc)
    {
        var hasMismatch = false;

        if (stored.InstitutionId != request.InstitutionId)
        {
            _logger.LogWarning("Duplicate txn_ref '{TxnRef}': institution_id mismatch — request '{Request}' vs stored '{Stored}'",
                request.TxnRef, request.InstitutionId, stored.InstitutionId);
            _trace.Write("DUPLICATE_FIELD_MISMATCH", $"institution_id: request='{request.InstitutionId}' vs stored='{stored.InstitutionId}'");
            hasMismatch = true;
        }

        if (stored.PolicyNumber != request.PolicyNumber)
        {
            _logger.LogWarning("Duplicate txn_ref '{TxnRef}': policy_number mismatch — request '{Request}' vs stored '{Stored}'",
                request.TxnRef, request.PolicyNumber, stored.PolicyNumber);
            _trace.Write("DUPLICATE_FIELD_MISMATCH", $"policy_number: request='{PaymentAdviceTraceLogger.MaskPolicyNumber(request.PolicyNumber)}' vs stored='{PaymentAdviceTraceLogger.MaskPolicyNumber(stored.PolicyNumber)}'");
            hasMismatch = true;
        }

        if (stored.Amount != request.Amount)
        {
            _logger.LogWarning("Duplicate txn_ref '{TxnRef}': amount mismatch — request '{Request}' vs stored '{Stored}'",
                request.TxnRef, request.Amount, stored.Amount);
            _trace.Write("DUPLICATE_FIELD_MISMATCH", $"amount: request={request.Amount} vs stored={stored.Amount}");
            hasMismatch = true;
        }

        if (!string.Equals(stored.Currency, request.Currency, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Duplicate txn_ref '{TxnRef}': currency mismatch — request '{Request}' vs stored '{Stored}'",
                request.TxnRef, request.Currency, stored.Currency);
            _trace.Write("DUPLICATE_FIELD_MISMATCH", $"currency: request='{request.Currency}' vs stored='{stored.Currency}'");
            hasMismatch = true;
        }

        if (Math.Abs((stored.TxnDateUtc - requestTxnDateUtc).TotalSeconds) > 1)
        {
            _logger.LogWarning("Duplicate txn_ref '{TxnRef}': txn_date mismatch — request '{Request}' vs stored '{Stored}'",
                request.TxnRef, requestTxnDateUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"), stored.TxnDateUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            _trace.Write("DUPLICATE_FIELD_MISMATCH", $"txn_date: request={requestTxnDateUtc:yyyy-MM-ddTHH:mm:ssZ} vs stored={stored.TxnDateUtc:yyyy-MM-ddTHH:mm:ssZ}");
            hasMismatch = true;
        }

        return hasMismatch;
    }

    private static ErrorResponse MakeError(string status, string message) => new()
    {
        Status = status,
        Message = message,
        Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
    };

    private static string GenerateBankingCcsRef()
    {
        // Timestamp prefix guarantees sortability/clustering.
        // Cryptographically secure random suffix mitigates collision risk.
        var nowStr = DateTime.UtcNow.ToString("yyMMddHHmmss");
        
        byte[] randomBytes = new byte[4];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(randomBytes);
        }
        var randomSuffix = Convert.ToHexString(randomBytes);
        
        return $"CCS-ID-{nowStr}-{randomSuffix}";
    }
}
