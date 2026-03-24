using System.Data;
using System.Security.Cryptography;
using System.Text;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class InstitutionAdminService : IInstitutionAdminService
{
    private readonly string _connectionString;

    public InstitutionAdminService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<InstitutionSearchViewModel> SearchAsync(InstitutionSearchViewModel query)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAllInstitutions", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@SearchTerm", SqlDbType.NVarChar, 100) { Value = string.IsNullOrEmpty(query.SearchTerm) ? DBNull.Value : query.SearchTerm });
        command.Parameters.Add(new SqlParameter("@Page", SqlDbType.Int) { Value = Math.Max(1, query.Page) });
        command.Parameters.Add(new SqlParameter("@PageSize", SqlDbType.Int) { Value = Math.Max(1, query.PageSize) });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<InstitutionAdminRecord>();
        int totalCount = 0;

        while (await reader.ReadAsync())
        {
            results.Add(new InstitutionAdminRecord
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                InstitutionId = reader.GetString(reader.GetOrdinal("InstitutionId")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                ApiKey = reader.IsDBNull(reader.GetOrdinal("ApiKey")) ? null : reader.GetString(reader.GetOrdinal("ApiKey")),
                ApiKeyHash = reader.IsDBNull(reader.GetOrdinal("ApiKeyHash")) ? null : reader.GetString(reader.GetOrdinal("ApiKeyHash")),
                CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
                TotalCount = reader.GetInt32(reader.GetOrdinal("TotalCount"))
            });
            totalCount = results.Last().TotalCount;
        }

        query.Results = results;
        query.TotalRecords = totalCount;
        return query;
    }

    public async Task<InstitutionAdminRecord?> GetByIdAsync(string institutionId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetInstitutionById", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new InstitutionAdminRecord
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                InstitutionId = reader.GetString(reader.GetOrdinal("InstitutionId")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                ApiKey = reader.IsDBNull(reader.GetOrdinal("ApiKey")) ? null : reader.GetString(reader.GetOrdinal("ApiKey")),
                ApiKeyHash = reader.IsDBNull(reader.GetOrdinal("ApiKeyHash")) ? null : reader.GetString(reader.GetOrdinal("ApiKeyHash")),
                CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc"))
            };
        }

        return null;
    }

    public async Task<(bool Success, string ApiKey, string Message)> CreateAsync(CreateInstitutionViewModel model, string performedBy)
    {
        string newApiKey = GenerateSecureApiKey();
        string apiKeyHash = ComputeSha256Hash(newApiKey);
        
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_CreateInstitution", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = model.InstitutionId });
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 100) { Value = model.Name });
        command.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });
        command.Parameters.Add(new SqlParameter("@ApiKey", SqlDbType.NVarChar, 128) { Value = newApiKey });
        command.Parameters.Add(new SqlParameter("@ApiKeyHash", SqlDbType.NVarChar, 256) { Value = apiKeyHash });

        command.Parameters.Add(new SqlParameter("@CreatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        var statusCodeParam = new SqlParameter("@ReturnStatusCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var messageParam = new SqlParameter("@ReturnMessage", SqlDbType.NVarChar, 255) { Direction = ParameterDirection.Output };

        command.Parameters.Add(statusCodeParam);
        command.Parameters.Add(messageParam);

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();

        int statusCode = (int)statusCodeParam.Value;
        string message = (string)messageParam.Value;

        if (statusCode == 0)
            return (true, newApiKey, message);

        return (false, string.Empty, message);
    }

    public async Task<(bool Success, string Message)> UpdateAsync(EditInstitutionViewModel model, string performedBy)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_UpdateInstitution", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = model.InstitutionId });
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 100) { Value = model.Name });
        command.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });

        command.Parameters.Add(new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        var statusCodeParam = new SqlParameter("@ReturnStatusCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var messageParam = new SqlParameter("@ReturnMessage", SqlDbType.NVarChar, 255) { Direction = ParameterDirection.Output };

        command.Parameters.Add(statusCodeParam);
        command.Parameters.Add(messageParam);

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();

        int statusCode = (int)statusCodeParam.Value;
        string message = (string)messageParam.Value;

        return (statusCode == 0, message);
    }

    public async Task<(bool Success, string NewApiKey, string Message)> RegenerateApiKeyAsync(string institutionId, string performedBy)
    {
        string newApiKey = GenerateSecureApiKey();
        string apiKeyHash = ComputeSha256Hash(newApiKey);
        
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_RegenerateApiKey", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });
        command.Parameters.Add(new SqlParameter("@NewApiKey", SqlDbType.NVarChar, 128) { Value = newApiKey });
        command.Parameters.Add(new SqlParameter("@NewApiKeyHash", SqlDbType.NVarChar, 256) { Value = apiKeyHash });

        command.Parameters.Add(new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        var statusCodeParam = new SqlParameter("@ReturnStatusCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var messageParam = new SqlParameter("@ReturnMessage", SqlDbType.NVarChar, 255) { Direction = ParameterDirection.Output };

        command.Parameters.Add(statusCodeParam);
        command.Parameters.Add(messageParam);

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();

        int statusCode = (int)statusCodeParam.Value;
        string message = (string)messageParam.Value;

        if (statusCode == 0)
            return (true, newApiKey, message);

        return (false, string.Empty, message);
    }

    private static string GenerateSecureApiKey()
    {
        var randomBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(randomBytes);
        }
        return "sk_ccs_" + Convert.ToBase64String(randomBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .Replace("=", "");
    }

    private static string ComputeSha256Hash(string rawData)
    {
        using var sha256Hash = SHA256.Create();
        byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(rawData));
        var builder = new StringBuilder();
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2"));
        }
        return builder.ToString();
    }

    public async Task<int> GetActiveRefreshTokenCountAsync(string institutionId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetActiveRefreshTokenCount", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });

        await connection.OpenAsync();
        var result = await command.ExecuteScalarAsync();
        
        if (result != null && int.TryParse(result.ToString(), out int count))
        {
            return count;
        }

        return 0;
    }

    public async Task<(bool Success, string Message)> RevokeAllRefreshTokensAsync(string institutionId, string performedBy)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_RevokeAllRefreshTokens", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@InstitutionId", SqlDbType.NVarChar, 20) { Value = institutionId });

        command.Parameters.Add(new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();

        return (true, "All refresh tokens revoked successfully.");
    }
}
