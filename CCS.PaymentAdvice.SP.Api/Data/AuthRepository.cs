using System.Data;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Api.Data;

public class AuthRepository : IAuthRepository
{
    private readonly string _connectionString;
    private readonly ILogger<AuthRepository> _logger;

    public AuthRepository(IConfiguration configuration, ILogger<AuthRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<(bool IsValid, string Name)> ValidateApiKeyAsync(string institutionId, string apiKeyHash)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand("sp_ValidateInstitutionApiKey", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });
            command.Parameters.Add(new SqlParameter("@ApiKeyHash", SqlDbType.NVarChar, 256) { Value = apiKeyHash });

            var isValidParam = new SqlParameter("@IsValid", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var nameParam = new SqlParameter("@Name", SqlDbType.NVarChar, 100) { Direction = ParameterDirection.Output };

            command.Parameters.Add(isValidParam);
            command.Parameters.Add(nameParam);

            await connection.OpenAsync();
            await command.ExecuteNonQueryAsync();

            // DBNull-safe reads — SP may leave @Name as NULL when no row matches
            bool isValid = isValidParam.Value is not DBNull && isValidParam.Value is bool b ? b : false;
            string name = nameParam.Value is not DBNull && nameParam.Value is string s ? s : string.Empty;

            return (isValid, name);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error while validating API key for institution '{InstitutionId}'", institutionId);
            return (false, string.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while validating API key for institution '{InstitutionId}'", institutionId);
            return (false, string.Empty);
        }
    }

    public async Task<RefreshTokenRecord?> GetRefreshTokenAsync(string tokenHash)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetRefreshToken", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@TokenHash", SqlDbType.NVarChar, 256) { Value = tokenHash });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new RefreshTokenRecord
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                InstitutionId = reader.GetString(reader.GetOrdinal("InstitutionId")),
                Token = reader.GetString(reader.GetOrdinal("Token")),
                ExpiresAtUtc = reader.GetDateTime(reader.GetOrdinal("ExpiresAtUtc")),
                IsRevoked = reader.GetBoolean(reader.GetOrdinal("IsRevoked")),
                CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
                InstitutionIsActive = reader.GetBoolean(reader.GetOrdinal("InstitutionIsActive"))
            };
        }

        return null;
    }

    public async Task RevokeRefreshTokenAsync(string tokenHash)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_RevokeRefreshToken", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@TokenHash", SqlDbType.NVarChar, 256) { Value = tokenHash });

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }

    public async Task InsertRefreshTokenAsync(string institutionId, string tokenHash, DateTime expiresAtUtc)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_InsertRefreshToken", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });
        command.Parameters.Add(new SqlParameter("@TokenHash", SqlDbType.NVarChar, 256) { Value = tokenHash });
        command.Parameters.Add(new SqlParameter("@ExpiresAtUtc", SqlDbType.DateTime2) { Value = expiresAtUtc });

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }
}
