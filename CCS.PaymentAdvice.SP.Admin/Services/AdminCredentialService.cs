using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class AdminCredentialService : IAdminCredentialService
{
    private readonly string _connectionString;

    public AdminCredentialService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public Task<(bool Success, string Message)> SendInviteAsync(int userId, string portalBaseUrl, string actor, string? ipAddress = null, string? userAgent = null)
        => ExecuteStatusCommandAsync(
            "sp_SendAdminUserInvite",
            new SqlParameter("@UserId", SqlDbType.Int) { Value = userId },
            new SqlParameter("@PortalBaseUrl", SqlDbType.NVarChar, 500) { Value = portalBaseUrl },
            new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor },
            new SqlParameter("@IpAddress", SqlDbType.NVarChar, 50) { Value = (object?)ipAddress ?? DBNull.Value },
            new SqlParameter("@UserAgent", SqlDbType.NVarChar, 500) { Value = (object?)userAgent ?? DBNull.Value });

    public Task<(bool Success, string Message)> RequestPasswordResetAsync(string loginId, string portalBaseUrl, string actor = "SELF", string? ipAddress = null, string? userAgent = null)
        => ExecuteStatusCommandAsync(
            "sp_RequestAdminPasswordReset",
            new SqlParameter("@LoginId", SqlDbType.NVarChar, 150) { Value = loginId.Trim() },
            new SqlParameter("@PortalBaseUrl", SqlDbType.NVarChar, 500) { Value = portalBaseUrl },
            new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor },
            new SqlParameter("@IpAddress", SqlDbType.NVarChar, 50) { Value = (object?)ipAddress ?? DBNull.Value },
            new SqlParameter("@UserAgent", SqlDbType.NVarChar, 500) { Value = (object?)userAgent ?? DBNull.Value });

    public Task<(bool Success, string Message)> UnlockAsync(int userId, string actor)
        => ExecuteStatusCommandAsync(
            "sp_UnlockAdminUser",
            new SqlParameter("@UserId", SqlDbType.Int) { Value = userId },
            new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor });

    public async Task<ResetTokenValidationResult> ValidateResetTokenAsync(string token)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ValidateAdminResetToken", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Token", SqlDbType.NVarChar, 200) { Value = token });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return new ResetTokenValidationResult(false, "Reset token is missing or invalid.", null, null);

        var status = reader.GetString(reader.GetOrdinal("Status"));
        var message = reader.GetString(reader.GetOrdinal("Message"));

        if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
            return new ResetTokenValidationResult(false, message, null, null);

        var username = reader.IsDBNull(reader.GetOrdinal("Username")) ? null : reader.GetString(reader.GetOrdinal("Username"));
        var email = reader.IsDBNull(reader.GetOrdinal("Email")) ? null : reader.GetString(reader.GetOrdinal("Email"));
        return new ResetTokenValidationResult(true, message, username, email);
    }

    public Task<(bool Success, string Message)> ResetPasswordAsync(string token, string passwordHash, string actor = "SELF")
        => ExecuteStatusCommandAsync(
            "sp_ResetAdminPasswordByToken",
            new SqlParameter("@Token", SqlDbType.NVarChar, 200) { Value = token },
            new SqlParameter("@PasswordHash", SqlDbType.NVarChar, 256) { Value = passwordHash },
            new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor });

    private async Task<(bool Success, string Message)> ExecuteStatusCommandAsync(string procedureName, params SqlParameter[] parameters)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(procedureName, connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.AddRange(parameters);

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return (false, "The database did not return a status row.");

        var status = reader.GetString(reader.GetOrdinal("Status"));
        var message = reader.GetString(reader.GetOrdinal("Message"));
        return (string.Equals(status, "success", StringComparison.OrdinalIgnoreCase), message);
    }
}
