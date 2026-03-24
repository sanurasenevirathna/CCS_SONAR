using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class SystemSettingsAdminService : ISystemSettingsAdminService
{
    private readonly string _connectionString;
    private readonly ILogger<SystemSettingsAdminService> _logger;

    public SystemSettingsAdminService(IConfiguration configuration, ILogger<SystemSettingsAdminService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<SecuritySettingsViewModel> GetSecuritySettingsAsync()
    {
        var vm = new SecuritySettingsViewModel();

        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Get current value
        using (var cmd = new SqlCommand("sp_GetSecurityEnabled", connection) { CommandType = CommandType.StoredProcedure })
        {
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                vm.SecurityEnabled = bool.TryParse(reader.GetString(reader.GetOrdinal("SettingValue")), out var b) && b;
                vm.LastUpdatedBy = reader.GetString(reader.GetOrdinal("UpdatedBy"));
                vm.LastUpdatedAtUtc = reader.GetDateTime(reader.GetOrdinal("UpdatedAtUtc"));
            }
        }

        // Get audit log
        using (var cmd = new SqlCommand("sp_GetSecurityAuditLog", connection) { CommandType = CommandType.StoredProcedure })
        {
            cmd.Parameters.Add(new SqlParameter("@Top", SqlDbType.Int) { Value = 20 });
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.RecentAudit.Add(new SecurityAuditEntry
                {
                    OldValue = reader.GetString(reader.GetOrdinal("OldValue")),
                    NewValue = reader.GetString(reader.GetOrdinal("NewValue")),
                    ChangedBy = reader.GetString(reader.GetOrdinal("ChangedBy")),
                    ChangedAtUtc = reader.GetDateTime(reader.GetOrdinal("ChangedAtUtc")),
                    SourceIP = reader.IsDBNull(reader.GetOrdinal("SourceIP")) ? null : reader.GetString(reader.GetOrdinal("SourceIP")),
                    Reason = reader.IsDBNull(reader.GetOrdinal("Reason")) ? null : reader.GetString(reader.GetOrdinal("Reason"))
                });
            }
        }

        return vm;
    }

    public async Task<(bool Success, string Message)> SetSecurityEnabledAsync(bool enabled, string performedBy, string? sourceIP, string? reason)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("sp_SetSecurityEnabled", connection) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.Add(new SqlParameter("@NewValue", SqlDbType.Bit) { Value = enabled });
            cmd.Parameters.Add(new SqlParameter("@ChangedBy", SqlDbType.NVarChar, 100) { Value = performedBy });
            cmd.Parameters.Add(new SqlParameter("@SourceIP", SqlDbType.NVarChar, 50) { Value = (object?)sourceIP ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@Reason", SqlDbType.NVarChar, 500) { Value = (object?)reason ?? DBNull.Value });

            await cmd.ExecuteNonQueryAsync();

            _logger.LogInformation("SecurityEnabled changed to {Enabled} by {PerformedBy} from {IP}",
                enabled, performedBy, sourceIP ?? "unknown");

            return (true, enabled
                ? "Security ENABLED — API authentication is now enforced."
                : "Security DISABLED — API is now open/public. All endpoints accessible without auth.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set SecurityEnabled");
            return (false, "Failed to update security setting. Please try again.");
        }
    }
}
