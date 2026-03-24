using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class DashboardService : IDashboardService
{
    private readonly string _connectionString;

    public DashboardService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<DashboardViewModel> GetDashboardStatsAsync()
    {
        var model = new DashboardViewModel();
        
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetDashboardStats", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        // 1st Result Set: Totals
        if (await reader.ReadAsync())
        {
            model.TotalInstitutions = reader.GetInt32(reader.GetOrdinal("TotalInstitutions"));
            model.ActiveInstitutions = reader.GetInt32(reader.GetOrdinal("ActiveInstitutions"));
            model.TodayPaymentAdvicesCount = reader.GetInt32(reader.GetOrdinal("TodayPaymentAdvicesCount"));
            model.TodayPaymentAdvicesAmount = reader.GetDecimal(reader.GetOrdinal("TodayPaymentAdvicesAmount"));
        }

        // 2nd Result Set: Recent Advices
        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                model.RecentAdvices.Add(MapPaymentAdviceRecord(reader));
            }
        }

        // 3rd Result Set: Failed SMS in last 24h
        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                model.FailedSmsList.Add(MapPaymentAdviceRecord(reader));
            }
        }

        return model;
    }

    private static PaymentAdviceAdminRecord MapPaymentAdviceRecord(SqlDataReader reader)
    {
        return new PaymentAdviceAdminRecord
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
    }
}
