using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class PaymentAdvicesAdminService : IPaymentAdvicesAdminService
{
    private readonly string _connectionString;

    public PaymentAdvicesAdminService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<PaymentAdviceSearchViewModel> SearchAsync(PaymentAdviceSearchViewModel query)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetPaymentAdvicesPaged", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = string.IsNullOrEmpty(query.InstitutionId) ? DBNull.Value : query.InstitutionId });
        command.Parameters.Add(new SqlParameter("@PolicyNumber", SqlDbType.NVarChar, 20) { Value = string.IsNullOrEmpty(query.PolicyNumber) ? DBNull.Value : query.PolicyNumber });
        command.Parameters.Add(new SqlParameter("@Status", SqlDbType.NVarChar, 20) { Value = string.IsNullOrEmpty(query.Status) ? DBNull.Value : query.Status });
        command.Parameters.Add(new SqlParameter("@FromDate", SqlDbType.DateTime2) { Value = query.FromDate.HasValue ? query.FromDate.Value : DBNull.Value });
        command.Parameters.Add(new SqlParameter("@ToDate", SqlDbType.DateTime2) { Value = query.ToDate.HasValue ? query.ToDate.Value : DBNull.Value });
        command.Parameters.Add(new SqlParameter("@Page", SqlDbType.Int) { Value = Math.Max(1, query.Page) });
        command.Parameters.Add(new SqlParameter("@PageSize", SqlDbType.Int) { Value = Math.Max(1, query.PageSize) });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<PaymentAdviceAdminRecord>();
        int totalCount = 0;

        while (await reader.ReadAsync())
        {
            var record = new PaymentAdviceAdminRecord
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                InstitutionId = reader.IsDBNull(reader.GetOrdinal("InstitutionId")) ? string.Empty : reader.GetString(reader.GetOrdinal("InstitutionId")),
                PolicyNumber = reader.GetString(reader.GetOrdinal("PolicyNumber")),
                Amount = reader.GetDecimal(reader.GetOrdinal("Amount")),
                Currency = reader.GetString(reader.GetOrdinal("Currency")),
                TxnRef = reader.GetString(reader.GetOrdinal("TxnRef")),
                TxnDateUtc = reader.GetDateTime(reader.GetOrdinal("TxnDateUtc")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                CcsRef = reader.GetString(reader.GetOrdinal("CcsRef")),
                ReceivedAtUtc = reader.GetDateTime(reader.GetOrdinal("ReceivedAtUtc")),
                SmsStatus = reader.IsDBNull(reader.GetOrdinal("SmsStatus")) ? null : reader.GetString(reader.GetOrdinal("SmsStatus")),
                SmsAttemptedAtUtc = reader.IsDBNull(reader.GetOrdinal("SmsAttemptedAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SmsAttemptedAtUtc")),
                SmsSentAtUtc = reader.IsDBNull(reader.GetOrdinal("SmsSentAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SmsSentAtUtc")),
                SmsFailureReason = reader.IsDBNull(reader.GetOrdinal("SmsFailureReason")) ? null : reader.GetString(reader.GetOrdinal("SmsFailureReason"))
            };
            results.Add(record);
            totalCount = reader.GetInt32(reader.GetOrdinal("TotalCount"));
        }

        query.Results = results;
        query.TotalRecords = totalCount;

        return query;
    }

    public async Task<PaymentAdviceAdminRecord?> GetDetailAsync(string txnRef)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetPaymentAdviceDetail", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@TxnRef", SqlDbType.NVarChar, 50) { Value = txnRef });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new PaymentAdviceAdminRecord
            {
                InstitutionId = reader.IsDBNull(reader.GetOrdinal("InstitutionId")) ? string.Empty : reader.GetString(reader.GetOrdinal("InstitutionId")),
                PolicyNumber = reader.GetString(reader.GetOrdinal("PolicyNumber")),
                Amount = reader.GetDecimal(reader.GetOrdinal("Amount")),
                Currency = reader.GetString(reader.GetOrdinal("Currency")),
                TxnRef = reader.GetString(reader.GetOrdinal("TxnRef")),
                TxnDateUtc = reader.GetDateTime(reader.GetOrdinal("TxnDateUtc")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                CcsRef = reader.GetString(reader.GetOrdinal("CcsRef")),
                ReceivedAtUtc = reader.GetDateTime(reader.GetOrdinal("ReceivedAtUtc")),
                SmsStatus = reader.IsDBNull(reader.GetOrdinal("SmsStatus")) ? null : reader.GetString(reader.GetOrdinal("SmsStatus")),
                SmsAttemptedAtUtc = reader.IsDBNull(reader.GetOrdinal("SmsAttemptedAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SmsAttemptedAtUtc")),
                SmsSentAtUtc = reader.IsDBNull(reader.GetOrdinal("SmsSentAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SmsSentAtUtc")),
                SmsFailureReason = reader.IsDBNull(reader.GetOrdinal("SmsFailureReason")) ? null : reader.GetString(reader.GetOrdinal("SmsFailureReason"))
            };
        }

        return null;
    }
}
