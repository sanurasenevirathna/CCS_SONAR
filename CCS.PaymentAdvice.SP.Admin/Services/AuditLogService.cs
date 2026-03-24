using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class AuditLogService : IAuditLogService
{
    private readonly string _connectionString;

    public AuditLogService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<AuditLogSearchViewModel> SearchAsync(AuditLogSearchViewModel query)
    {
        query.Results = await GetAsync(query);
        return query;
    }

    public async Task<List<AuditTrailRecord>> GetAsync(AuditLogSearchViewModel query)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("usp_GetAuditTrail", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@strTableName", SqlDbType.VarChar, 100) { Value = query.TableName });
        command.Parameters.Add(new SqlParameter("@strRecordKey", SqlDbType.VarChar, 100) { Value = (object?)query.RecordKey ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@strActionType", SqlDbType.VarChar, 20) { Value = (object?)query.ActionType ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@strUserAd", SqlDbType.VarChar, 50) { Value = (object?)query.UserAd ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@strSearchText", SqlDbType.VarChar, 100) { Value = (object?)query.SearchText ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@dtmFromDate", SqlDbType.DateTime) { Value = (object?)query.FromDate ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@dtmToDate", SqlDbType.DateTime) { Value = (object?)query.ToDate ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@intTop", SqlDbType.Int) { Value = Math.Max(1, query.Top) });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<AuditTrailRecord>();

        while (await reader.ReadAsync())
        {
            results.Add(new AuditTrailRecord
            {
                AuditId = reader.GetInt32(reader.GetOrdinal("intAuditId")),
                TableName = reader.GetString(reader.GetOrdinal("strTableName")),
                ActionType = reader.GetString(reader.GetOrdinal("strActionType")),
                RecordKey = reader.IsDBNull(reader.GetOrdinal("strRecordKey")) ? string.Empty : reader.GetString(reader.GetOrdinal("strRecordKey")),
                FieldName = reader.IsDBNull(reader.GetOrdinal("strFieldName")) ? string.Empty : reader.GetString(reader.GetOrdinal("strFieldName")),
                OldValue = reader.IsDBNull(reader.GetOrdinal("strOldValue")) ? null : reader.GetString(reader.GetOrdinal("strOldValue")),
                NewValue = reader.IsDBNull(reader.GetOrdinal("strNewValue")) ? null : reader.GetString(reader.GetOrdinal("strNewValue")),
                UserAd = reader.IsDBNull(reader.GetOrdinal("strUserAd")) ? string.Empty : reader.GetString(reader.GetOrdinal("strUserAd")),
                ActionDate = reader.GetDateTime(reader.GetOrdinal("dtmActionDate"))
            });
        }

        return results;
    }
}
