using Microsoft.Data.SqlClient;
using CCS.PaymentAdvice.SP.Api.Data.Models;

namespace CCS.PaymentAdvice.SP.Api.Data;

public class PaymentAdviceRepository : IPaymentAdviceRepository
{
    private readonly string _connectionString;

    public PaymentAdviceRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing connection string 'DefaultConnection'.");
    }

    public async Task<PaymentAdviceRecord?> GetByTxnRefAsync(string txnRef, string? institutionId)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using var cmd = new SqlCommand("sp_GetPaymentAdviceByTxnRef", conn)
        {
            CommandType = System.Data.CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@TxnRef", txnRef);
        cmd.Parameters.Add(new SqlParameter("@InstitutionId", System.Data.SqlDbType.NVarChar, 20)
        {
            Value = (object?)institutionId ?? DBNull.Value
        });

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return MapPaymentAdvice(reader);
    }

    public async Task<InstitutionRecord?> GetInstitutionAsync(string institutionId)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using var cmd = new SqlCommand("sp_ValidateInstitution", conn)
        {
            CommandType = System.Data.CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@InstitutionId", institutionId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new InstitutionRecord
        {
            InstitutionId = reader.GetString(reader.GetOrdinal("InstitutionId")),
            Name          = reader.GetString(reader.GetOrdinal("Name")),
            IsActive      = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }

    public async Task<PolicyRecord?> GetPolicyAsync(string policyNumber)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using var cmd = new SqlCommand("sp_ValidatePolicy", conn)
        {
            CommandType = System.Data.CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@PolicyNumber", policyNumber);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        var contactOrdinal = reader.GetOrdinal("ContactNumber");
        return new PolicyRecord
        {
            PolicyNumber  = reader.GetString(reader.GetOrdinal("PolicyNumber")),
            IsActive      = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            ContactNumber = reader.IsDBNull(contactOrdinal) ? null : reader.GetString(contactOrdinal)
        };
    }

    public async Task<int> InsertPaymentAdviceAsync(InsertPaymentAdviceParams p)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using var cmd = new SqlCommand("sp_InsertPaymentAdvice", conn)
        {
            CommandType = System.Data.CommandType.StoredProcedure,
            CommandTimeout = 30
        };

        cmd.Parameters.Add(new SqlParameter("@InstitutionId", System.Data.SqlDbType.NVarChar, 20) { Value = (object?)p.InstitutionId ?? DBNull.Value });
        cmd.Parameters.Add(new SqlParameter("@PolicyNumber", System.Data.SqlDbType.NVarChar, 50) { Value = p.PolicyNumber });
        cmd.Parameters.Add(new SqlParameter("@Amount", System.Data.SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = p.Amount });
        cmd.Parameters.Add(new SqlParameter("@Currency", System.Data.SqlDbType.Char, 3) { Value = p.Currency });
        cmd.Parameters.Add(new SqlParameter("@TxnRef", System.Data.SqlDbType.NVarChar, 50) { Value = p.TxnRef });
        cmd.Parameters.Add(new SqlParameter("@TxnDateUtc", System.Data.SqlDbType.DateTime2) { Value = p.TxnDateUtc });
        cmd.Parameters.Add(new SqlParameter("@Status", System.Data.SqlDbType.NVarChar, 20) { Value = p.Status });
        cmd.Parameters.Add(new SqlParameter("@CcsRef", System.Data.SqlDbType.NVarChar, 50) { Value = p.CcsRef });
        cmd.Parameters.Add(new SqlParameter("@ReceivedAtUtc", System.Data.SqlDbType.DateTime2) { Value = p.ReceivedAtUtc });

        var newIdParam = new SqlParameter("@NewId", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        var statusParam = new SqlParameter("@ReturnStatusCode", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        var msgParam = new SqlParameter("@ReturnMessage", System.Data.SqlDbType.NVarChar, 200) { Direction = System.Data.ParameterDirection.Output };

        cmd.Parameters.Add(newIdParam);
        cmd.Parameters.Add(statusParam);
        cmd.Parameters.Add(msgParam);

        await cmd.ExecuteNonQueryAsync();

        if (statusParam.Value != DBNull.Value)
        {
            int statusCode = (int)statusParam.Value;
            if (statusCode == 1) throw new SqlExceptionHelper.DuplicateTxnRefException("Duplicate transaction reference.");
            if (statusCode == 2) throw new Exception($"DB Error: {msgParam.Value}");
        }

        return (int)newIdParam.Value;
    }

    public async Task UpdateSmsFieldsAsync(int id, string smsStatus, DateTime? attemptedAt, DateTime? sentAt, string? failureReason)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using var cmd = new SqlCommand("sp_UpdateSmsFields", conn)
        {
            CommandType = System.Data.CommandType.StoredProcedure
        };

        cmd.Parameters.AddWithValue("@Id",                id);
        cmd.Parameters.AddWithValue("@SmsStatus",         smsStatus);
        cmd.Parameters.AddWithValue("@SmsAttemptedAtUtc", (object?)attemptedAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SmsSentAtUtc",      (object?)sentAt      ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SmsFailureReason",  (object?)failureReason ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    // ── helpers ──

    private static PaymentAdviceRecord MapPaymentAdvice(SqlDataReader r)
    {
        int Ord(string col) => r.GetOrdinal(col);

        return new PaymentAdviceRecord
        {
            Id                 = r.GetInt32(Ord("Id")),
            InstitutionId      = r.IsDBNull(Ord("InstitutionId")) ? null : r.GetString(Ord("InstitutionId")),
            PolicyNumber       = r.GetString(Ord("PolicyNumber")),
            Amount             = r.GetDecimal(Ord("Amount")),
            Currency           = r.GetString(Ord("Currency")),
            TxnRef             = r.GetString(Ord("TxnRef")),
            TxnDateUtc         = r.GetDateTime(Ord("TxnDateUtc")),
            Status             = r.GetString(Ord("Status")),
            CcsRef             = r.GetString(Ord("CcsRef")),
            ReceivedAtUtc      = r.GetDateTime(Ord("ReceivedAtUtc")),
            SmsStatus          = r.IsDBNull(Ord("SmsStatus"))          ? null : r.GetString(Ord("SmsStatus")),
            SmsAttemptedAtUtc  = r.IsDBNull(Ord("SmsAttemptedAtUtc"))  ? null : r.GetDateTime(Ord("SmsAttemptedAtUtc")),
            SmsSentAtUtc       = r.IsDBNull(Ord("SmsSentAtUtc"))       ? null : r.GetDateTime(Ord("SmsSentAtUtc")),
            SmsFailureReason   = r.IsDBNull(Ord("SmsFailureReason"))   ? null : r.GetString(Ord("SmsFailureReason"))
        };
    }
}
