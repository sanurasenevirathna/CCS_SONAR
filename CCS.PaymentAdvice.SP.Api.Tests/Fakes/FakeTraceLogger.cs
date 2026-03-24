using CCS.PaymentAdvice.SP.Api.Logging;

namespace CCS.PaymentAdvice.SP.Api.Tests.Fakes;

/// <summary>
/// In-memory trace logger for unit tests.
/// Captures all trace calls so tests can assert on lifecycle events.
/// </summary>
public class FakeTraceLogger : IPaymentAdviceTraceLogger
{
    public List<(string Step, string Message)> Entries { get; } = new();
    public string? BegunTxnRef { get; private set; }
    public string? EndStatus { get; private set; }
    public string? EndCcsRef { get; private set; }
    public long? EndDurationMs { get; private set; }
    public Exception? RecordedException { get; private set; }

    public void Begin(string txnRef, string policyNumber, string institutionId)
    {
        BegunTxnRef = txnRef;
        Entries.Add(("BEGIN", $"txn_ref={txnRef}, policy={policyNumber}, institution={institutionId}"));
    }

    public void Write(string stepName, string message)
    {
        Entries.Add((stepName, message));
    }

    public void End(string status, string? ccsRef, long durationMs)
    {
        EndStatus = status;
        EndCcsRef = ccsRef;
        EndDurationMs = durationMs;
        Entries.Add(("END", $"status={status}, ccs_ref={ccsRef}, duration={durationMs}ms"));
    }

    public void Error(Exception exception, string safeMessage)
    {
        RecordedException = exception;
        Entries.Add(("ERROR", safeMessage));
    }

    public bool HasStep(string stepName) =>
        Entries.Any(e => e.Step == stepName);

    public string? GetMessage(string stepName) =>
        Entries.FirstOrDefault(e => e.Step == stepName).Message;
}
