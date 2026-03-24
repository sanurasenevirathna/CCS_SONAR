using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.Data.Models;

namespace CCS.PaymentAdvice.SP.Api.Tests.Fakes;

/// <summary>
/// In-memory fake of IPaymentAdviceRepository for unit tests.
/// Stores records in Dictionary — replaces the EF In-Memory DB.
/// </summary>
public class FakePaymentAdviceRepository : IPaymentAdviceRepository
{
    // Seed data — set in constructor
    private readonly List<InstitutionRecord> _institutions;
    private readonly List<PolicyRecord> _policies;
    private readonly Dictionary<string, PaymentAdviceRecord> _advices = new();
    private int _nextId = 1;

    public FakePaymentAdviceRepository(
        List<InstitutionRecord>? institutions = null,
        List<PolicyRecord>? policies = null)
    {
        _institutions = institutions ?? new List<InstitutionRecord>();
        _policies = policies ?? new List<PolicyRecord>();
    }

    public Task<PaymentAdviceRecord?> GetByTxnRefAsync(string txnRef, string? institutionId)
    {
        _advices.TryGetValue(txnRef, out var record);
        if (record != null && record.InstitutionId != institutionId)
            record = null;
        return Task.FromResult(record);
    }

    public Task<InstitutionRecord?> GetInstitutionAsync(string institutionId)
    {
        var record = _institutions.FirstOrDefault(i => i.InstitutionId == institutionId);
        return Task.FromResult(record);
    }

    public Task<PolicyRecord?> GetPolicyAsync(string policyNumber)
    {
        var record = _policies.FirstOrDefault(p => p.PolicyNumber == policyNumber);
        return Task.FromResult(record);
    }

    public Task<int> InsertPaymentAdviceAsync(InsertPaymentAdviceParams p)
    {
        var id = _nextId++;
        var record = new PaymentAdviceRecord
        {
            Id = id,
            InstitutionId = p.InstitutionId,
            PolicyNumber = p.PolicyNumber,
            Amount = p.Amount,
            Currency = p.Currency,
            TxnRef = p.TxnRef,
            TxnDateUtc = p.TxnDateUtc,
            Status = p.Status,
            CcsRef = p.CcsRef,
            ReceivedAtUtc = p.ReceivedAtUtc,
            SmsStatus = null
        };
        _advices[p.TxnRef] = record;
        return Task.FromResult(id);
    }

    public Task UpdateSmsFieldsAsync(int id, string smsStatus, DateTime? attemptedAt, DateTime? sentAt, string? failureReason)
    {
        var record = _advices.Values.FirstOrDefault(r => r.Id == id);
        if (record != null)
        {
            record.SmsStatus = smsStatus;
            record.SmsAttemptedAtUtc = attemptedAt;
            record.SmsSentAtUtc = sentAt;
            record.SmsFailureReason = failureReason;
        }
        return Task.CompletedTask;
    }
}
