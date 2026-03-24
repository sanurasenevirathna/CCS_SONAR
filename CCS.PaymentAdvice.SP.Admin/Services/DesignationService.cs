using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class DesignationService : IDesignationService
{
    private readonly string _connectionString;
    private readonly ILogger<DesignationService> _logger;

    public DesignationService(IConfiguration configuration, ILogger<DesignationService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<List<DesignationOptionItem>> GetAllAsync(bool activeOnly = true)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAllDesignations", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@ActiveOnly", SqlDbType.Bit) { Value = activeOnly });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<DesignationOptionItem>();
        while (await reader.ReadAsync())
        {
            results.Add(new DesignationOptionItem
            {
                DesignationId   = reader.GetInt32(reader.GetOrdinal("DesignationId")),
                DesignationName = reader.GetString(reader.GetOrdinal("DesignationName"))
            });
        }
        return results;
    }

    public async Task<List<DesignationRecord>> GetAllForManagementAsync()
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ManageDesignation", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.VarChar, 20) { Value = "LIST" });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<DesignationRecord>();
        while (await reader.ReadAsync())
        {
            results.Add(ReadDesignationRecord(reader));
        }
        return results;
    }

    public async Task<DesignationRecord?> GetByIdAsync(int designationId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ManageDesignation", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@Action",        SqlDbType.VarChar, 20) { Value = "GETBYID" });
        command.Parameters.Add(new SqlParameter("@DesignationId", SqlDbType.Int)         { Value = designationId });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
            return ReadDesignationRecord(reader);

        return null;
    }

    public async Task<(bool Success, string Message)> UpsertAsync(DesignationEditModel model, string performedBy)
    {
        try
        {
            var action = model.DesignationId.HasValue && model.DesignationId > 0 ? "UPDATE" : "INSERT";

            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand("sp_ManageDesignation", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new SqlParameter("@Action",          SqlDbType.VarChar, 20)   { Value = action });
            command.Parameters.Add(new SqlParameter("@DesignationId",   SqlDbType.Int)           { Value = model.DesignationId.HasValue && model.DesignationId > 0 ? model.DesignationId.Value : (object)DBNull.Value });
            command.Parameters.Add(new SqlParameter("@DesignationName", SqlDbType.NVarChar, 100) { Value = model.DesignationName.Trim() });
            command.Parameters.Add(new SqlParameter("@IsActive",        SqlDbType.Bit)           { Value = model.IsActive });
            command.Parameters.Add(new SqlParameter("@PerformedBy",     SqlDbType.NVarChar, 50)  { Value = performedBy });

            await connection.OpenAsync();
            using var reader = await command.ExecuteReaderAsync();

            var verb = action == "UPDATE" ? "updated" : "created";
            return (true, $"Designation '{model.DesignationName}' {verb} successfully.");
        }
        catch (SqlException ex) when (ex.Number == 50000 && ex.Message.Contains("already exists"))
        {
            return (false, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upsert designation");
            return (false, "Failed to save designation. Please try again.");
        }
    }

    public async Task<(bool Success, string Message)> ToggleActiveAsync(int designationId, string performedBy)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand("sp_ManageDesignation", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new SqlParameter("@Action",        SqlDbType.VarChar, 20) { Value = "TOGGLEACTIVE" });
            command.Parameters.Add(new SqlParameter("@DesignationId", SqlDbType.Int)         { Value = designationId });
            command.Parameters.Add(new SqlParameter("@PerformedBy",   SqlDbType.NVarChar, 50) { Value = performedBy });

            await connection.OpenAsync();
            using var reader = await command.ExecuteReaderAsync();

            bool newState = false;
            if (await reader.ReadAsync())
                newState = reader.GetBoolean(0);

            return (true, newState ? "Designation activated." : "Designation deactivated.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle designation {Id}", designationId);
            return (false, "Failed to update designation status.");
        }
    }

    private static DesignationRecord ReadDesignationRecord(SqlDataReader reader)
    {
        int ordId     = reader.GetOrdinal("DesignationId");
        int ordName   = reader.GetOrdinal("DesignationName");
        int ordActive = reader.GetOrdinal("IsActive");
        int ordAddBy  = reader.GetOrdinal("AddedBy");
        int ordAddAt  = reader.GetOrdinal("AddedAtUtc");
        int ordUpdBy  = reader.GetOrdinal("UpdatedBy");
        int ordUpdAt  = reader.GetOrdinal("UpdatedAtUtc");

        var record = new DesignationRecord
        {
            DesignationId   = reader.GetInt32(ordId),
            DesignationName = reader.GetString(ordName),
            IsActive        = reader.GetBoolean(ordActive),
            AddedBy         = reader.IsDBNull(ordAddBy) ? null : reader.GetString(ordAddBy),
            AddedAtUtc      = reader.GetDateTime(ordAddAt),
            UpdatedBy       = reader.IsDBNull(ordUpdBy) ? null : reader.GetString(ordUpdBy),
            UpdatedAtUtc    = reader.IsDBNull(ordUpdAt) ? null : reader.GetDateTime(ordUpdAt)
        };

        // UserCount is only present in LIST result
        int ucOrd = -1;
        try { ucOrd = reader.GetOrdinal("UserCount"); } catch { }
        if (ucOrd >= 0 && !reader.IsDBNull(ucOrd))
            record.UserCount = reader.GetInt32(ucOrd);

        return record;
    }
}
