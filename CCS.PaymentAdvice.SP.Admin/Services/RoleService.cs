using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class RoleService : IRoleService
{
    private readonly string _connectionString;
    private readonly ILogger<RoleService> _logger;

    public RoleService(IConfiguration configuration, ILogger<RoleService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<List<RoleListItem>> GetAllRolesAsync(bool activeOnly = false)
    {
        var roles = new List<RoleListItem>();

        using var conn = new SqlConnection(_connectionString);
        using var cmd = new SqlCommand("sp_GetAllRoles", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(new SqlParameter("@ActiveOnly", SqlDbType.Bit) { Value = activeOnly });

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            roles.Add(new RoleListItem
            {
                RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                RoleDesc = reader.IsDBNull(reader.GetOrdinal("RoleDesc")) ? null : reader.GetString(reader.GetOrdinal("RoleDesc")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                FeatureCount = reader.GetInt32(reader.GetOrdinal("FeatureCount")),
                UserCount = reader.GetInt32(reader.GetOrdinal("UserCount")),
                CreatedBy = reader.GetString(reader.GetOrdinal("CreatedBy")),
                CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
                UpdatedBy = reader.IsDBNull(reader.GetOrdinal("UpdatedBy")) ? null : reader.GetString(reader.GetOrdinal("UpdatedBy")),
                UpdatedAtUtc = reader.IsDBNull(reader.GetOrdinal("UpdatedAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("UpdatedAtUtc"))
            });
        }

        return roles;
    }

    public async Task<RoleDetailViewModel?> GetRoleByIdAsync(int roleId)
    {
        using var conn = new SqlConnection(_connectionString);
        using var cmd = new SqlCommand("sp_GetRoleById", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(new SqlParameter("@RoleId", SqlDbType.Int) { Value = roleId });

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        RoleDetailViewModel? role = null;

        // Result set 1: Role header
        if (await reader.ReadAsync())
        {
            role = new RoleDetailViewModel
            {
                RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                RoleDesc = reader.IsDBNull(reader.GetOrdinal("RoleDesc")) ? null : reader.GetString(reader.GetOrdinal("RoleDesc")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            };
        }

        if (role == null) return null;

        // Result set 2: Assigned features
        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                role.AssignedFeatures.Add(new FeatureItem
                {
                    FeatureId = reader.GetInt32(reader.GetOrdinal("FeatureId")),
                    FeatureName = reader.GetString(reader.GetOrdinal("FeatureName")),
                    FeatureCategory = reader.GetString(reader.GetOrdinal("FeatureCategory")),
                    FeatureDesc = reader.IsDBNull(reader.GetOrdinal("FeatureDesc")) ? null : reader.GetString(reader.GetOrdinal("FeatureDesc")),
                    IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                });
            }
        }

        return role;
    }

    public async Task<List<FeatureItem>> GetAllFeaturesAsync(bool activeOnly = true)
    {
        var features = new List<FeatureItem>();

        using var conn = new SqlConnection(_connectionString);
        using var cmd = new SqlCommand("sp_GetAllFeatures", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(new SqlParameter("@ActiveOnly", SqlDbType.Bit) { Value = activeOnly });

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            features.Add(new FeatureItem
            {
                FeatureId = reader.GetInt32(reader.GetOrdinal("FeatureId")),
                FeatureName = reader.GetString(reader.GetOrdinal("FeatureName")),
                FeatureCategory = reader.GetString(reader.GetOrdinal("FeatureCategory")),
                FeatureDesc = reader.IsDBNull(reader.GetOrdinal("FeatureDesc")) ? null : reader.GetString(reader.GetOrdinal("FeatureDesc")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            });
        }

        return features;
    }

    public async Task<(bool Success, string Message)> UpsertRoleAsync(RoleEditModel model, string performedBy)
    {
        try
        {
            using var conn = new SqlConnection(_connectionString);
            using var cmd = new SqlCommand("sp_UpsertRole", conn) { CommandType = CommandType.StoredProcedure };

            cmd.Parameters.Add(new SqlParameter("@RoleId", SqlDbType.Int) { Value = model.RoleId.HasValue && model.RoleId > 0 ? model.RoleId.Value : (object)DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@RoleName", SqlDbType.NVarChar, 50) { Value = model.RoleName.Trim() });
            cmd.Parameters.Add(new SqlParameter("@RoleDesc", SqlDbType.NVarChar, 250) { Value = (object?)model.RoleDesc?.Trim() ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });
            cmd.Parameters.Add(new SqlParameter("@FeatureIds", SqlDbType.NVarChar, -1) { Value = model.FeatureIds.Count > 0 ? string.Join(",", model.FeatureIds) : (object)DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@PerformedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();

            int resultId = 0;
            if (await reader.ReadAsync())
                resultId = reader.GetInt32(0);

            var action = model.RoleId.HasValue && model.RoleId > 0 ? "updated" : "created";
            return (true, $"Role '{model.RoleName}' {action} successfully.");
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {
            return (false, $"A role named '{model.RoleName}' already exists.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upsert role");
            return (false, "Failed to save role. Please try again.");
        }
    }

    public async Task<List<UserFeatureItem>> GetUserFeaturesAsync(string username)
    {
        var features = new List<UserFeatureItem>();

        using var conn = new SqlConnection(_connectionString);
        using var cmd = new SqlCommand("sp_GetUserFeatures", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add(new SqlParameter("@Username", SqlDbType.NVarChar, 50) { Value = username });

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            features.Add(new UserFeatureItem
            {
                FeatureId = reader.GetInt32(reader.GetOrdinal("FeatureId")),
                FeatureName = reader.GetString(reader.GetOrdinal("FeatureName")),
                FeatureCategory = reader.GetString(reader.GetOrdinal("FeatureCategory"))
            });
        }

        return features;
    }
}
