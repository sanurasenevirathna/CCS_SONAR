using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class AdminAuthService : IAdminAuthService
{
    private readonly string _connectionString;

    public AdminAuthService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<AdminAuthResult> ValidateUserAsync(string username, string password, string? ipAddress = null, string? userAgent = null)
    {
        var normalizedUsername = username.Trim().ToLowerInvariant();

        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ValidateAdminUser", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Username", SqlDbType.NVarChar, 50) { Value = normalizedUsername });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return new AdminAuthResult(false, 0, null, string.Empty, false, "not_found", "Invalid login attempt.", false);

        int userId = reader.GetInt32(reader.GetOrdinal("Id"));
        int? roleId = reader.IsDBNull(reader.GetOrdinal("RoleId")) ? null : reader.GetInt32(reader.GetOrdinal("RoleId"));
        string role = reader.GetString(reader.GetOrdinal("RoleName"));
        bool isActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
        bool credentialIsActive = reader.GetBoolean(reader.GetOrdinal("CredentialIsActive"));
        bool isActivated = reader.GetBoolean(reader.GetOrdinal("IsActivated"));
        bool isLocked = reader.GetBoolean(reader.GetOrdinal("IsLocked"));
        bool mustChangePassword = reader.GetBoolean(reader.GetOrdinal("MustChangePassword"));
        string? dbHash = reader.IsDBNull(reader.GetOrdinal("PasswordHash")) ? null : reader.GetString(reader.GetOrdinal("PasswordHash"));

        if (!isActive || !credentialIsActive)
            return new AdminAuthResult(false, userId, roleId, role, false, "inactive", "Your account is inactive. Please contact the administrator.", mustChangePassword);

        if (!isActivated)
            return new AdminAuthResult(false, userId, roleId, role, true, "not_activated", "Account not activated. Use the invite or password reset link sent to your email.", mustChangePassword);

        if (isLocked)
            return new AdminAuthResult(false, userId, roleId, role, true, "locked", "Account is locked due to multiple failed attempts. Please request an unlock or wait for the lock window to expire.", mustChangePassword);

        if (dbHash == null)
            return new AdminAuthResult(false, userId, roleId, role, true, "not_activated", "Account not activated. Use the invite or password reset link sent to your email.", mustChangePassword);

        var hasher = new PasswordHasher<object>();
        var verifyResult = hasher.VerifyHashedPassword(null!, dbHash, password);

        if (verifyResult == PasswordVerificationResult.Success || verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            return new AdminAuthResult(true, userId, roleId, role, true, "success", string.Empty, mustChangePassword);
        }

        await reader.DisposeAsync();

        await RegisterFailedLoginAsync(normalizedUsername, ipAddress, userAgent);

        using var reloadCommand = new SqlCommand("sp_ValidateAdminUser", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        reloadCommand.Parameters.Add(new SqlParameter("@Username", SqlDbType.NVarChar, 50) { Value = normalizedUsername });

        using var reloadReader = await reloadCommand.ExecuteReaderAsync();
        if (await reloadReader.ReadAsync() && reloadReader.GetBoolean(reloadReader.GetOrdinal("IsLocked")))
            return new AdminAuthResult(false, userId, roleId, role, true, "locked", "Account is locked due to multiple failed attempts. Please request an unlock or wait for the lock window to expire.", mustChangePassword);

        return new AdminAuthResult(false, userId, roleId, role, true, "invalid", "Invalid login attempt.", mustChangePassword);
    }

    public async Task UpdateLastLoginAsync(string username, string? ipAddress = null, string? userAgent = null)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_UpdateAdminLastLogin", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Username", SqlDbType.NVarChar, 50) { Value = username.Trim().ToLowerInvariant() });
        command.Parameters.Add(new SqlParameter("@IpAddress", SqlDbType.NVarChar, 50) { Value = (object?)ipAddress ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@UserAgent", SqlDbType.NVarChar, 500) { Value = (object?)userAgent ?? DBNull.Value });

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }

    private async Task RegisterFailedLoginAsync(string username, string? ipAddress, string? userAgent)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_RegisterAdminFailedLogin", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Username", SqlDbType.NVarChar, 50) { Value = username });
        command.Parameters.Add(new SqlParameter("@IpAddress", SqlDbType.NVarChar, 50) { Value = (object?)ipAddress ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@UserAgent", SqlDbType.NVarChar, 500) { Value = (object?)userAgent ?? DBNull.Value });

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }
}
