using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class UnitService : IUnitService
{
    private readonly string _connectionString;
    private readonly ILogger<UnitService> _logger;

    public UnitService(IConfiguration configuration, ILogger<UnitService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<List<UnitOptionItem>> GetAllAsync(bool activeOnly = true)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAllUnits", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@ActiveOnly", SqlDbType.Bit) { Value = activeOnly });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<UnitOptionItem>();
        while (await reader.ReadAsync())
        {
            results.Add(new UnitOptionItem
            {
                UnitId   = reader.GetInt32(reader.GetOrdinal("UnitId")),
                UnitName = reader.GetString(reader.GetOrdinal("UnitName")),
                UnitType = reader.GetString(reader.GetOrdinal("UnitType"))
            });
        }
        return results;
    }

    public async Task<List<UnitRecord>> GetAllForManagementAsync()
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ManageUnit", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.VarChar, 20) { Value = "LIST" });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<UnitRecord>();
        while (await reader.ReadAsync())
        {
            results.Add(ReadUnitRecord(reader));
        }
        return results;
    }

    public async Task<UnitRecord?> GetByIdAsync(int unitId)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_ManageUnit", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.VarChar, 20) { Value = "GETBYID" });
        command.Parameters.Add(new SqlParameter("@UnitId", SqlDbType.Int)         { Value = unitId });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
            return ReadUnitRecord(reader);

        return null;
    }

    public async Task<(bool Success, string Message)> UpsertAsync(UnitEditModel model, string performedBy)
    {
        try
        {
            var action = model.UnitId.HasValue && model.UnitId > 0 ? "UPDATE" : "INSERT";

            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand("sp_ManageUnit", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new SqlParameter("@Action",      SqlDbType.VarChar, 20)   { Value = action });
            command.Parameters.Add(new SqlParameter("@UnitId",      SqlDbType.Int)           { Value = model.UnitId.HasValue && model.UnitId > 0 ? model.UnitId.Value : (object)DBNull.Value });
            command.Parameters.Add(new SqlParameter("@UnitName",    SqlDbType.NVarChar, 100) { Value = model.UnitName.Trim() });
            command.Parameters.Add(new SqlParameter("@UnitType",    SqlDbType.VarChar, 5)    { Value = model.UnitType });
            command.Parameters.Add(new SqlParameter("@IsActive",    SqlDbType.Bit)           { Value = model.IsActive });
            command.Parameters.Add(new SqlParameter("@PerformedBy", SqlDbType.NVarChar, 50)  { Value = performedBy });

            await connection.OpenAsync();
            using var reader = await command.ExecuteReaderAsync();

            var verb = action == "UPDATE" ? "updated" : "created";
            return (true, $"Unit '{model.UnitName}' {verb} successfully.");
        }
        catch (SqlException ex) when (ex.Number == 50000 && ex.Message.Contains("already exists"))
        {
            return (false, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upsert unit");
            return (false, "Failed to save unit. Please try again.");
        }
    }

    public async Task<(bool Success, string Message)> ToggleActiveAsync(int unitId, string performedBy)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand("sp_ManageUnit", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add(new SqlParameter("@Action",      SqlDbType.VarChar, 20)  { Value = "TOGGLEACTIVE" });
            command.Parameters.Add(new SqlParameter("@UnitId",      SqlDbType.Int)          { Value = unitId });
            command.Parameters.Add(new SqlParameter("@PerformedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

            await connection.OpenAsync();
            using var reader = await command.ExecuteReaderAsync();

            bool newState = false;
            if (await reader.ReadAsync())
                newState = reader.GetBoolean(0);

            return (true, newState ? "Unit activated." : "Unit deactivated.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle unit {Id}", unitId);
            return (false, "Failed to update unit status.");
        }
    }

    private static UnitRecord ReadUnitRecord(SqlDataReader reader)
    {
        int ordId     = reader.GetOrdinal("UnitId");
        int ordName   = reader.GetOrdinal("UnitName");
        int ordType   = reader.GetOrdinal("UnitType");
        int ordActive = reader.GetOrdinal("IsActive");
        int ordAddBy  = reader.GetOrdinal("AddedBy");
        int ordAddAt  = reader.GetOrdinal("AddedAtUtc");
        int ordUpdBy  = reader.GetOrdinal("UpdatedBy");
        int ordUpdAt  = reader.GetOrdinal("UpdatedAtUtc");

        var record = new UnitRecord
        {
            UnitId       = reader.GetInt32(ordId),
            UnitName     = reader.GetString(ordName),
            UnitType     = reader.GetString(ordType),
            IsActive     = reader.GetBoolean(ordActive),
            AddedBy      = reader.IsDBNull(ordAddBy) ? null : reader.GetString(ordAddBy),
            AddedAtUtc   = reader.GetDateTime(ordAddAt),
            UpdatedBy    = reader.IsDBNull(ordUpdBy) ? null : reader.GetString(ordUpdBy),
            UpdatedAtUtc = reader.IsDBNull(ordUpdAt) ? null : reader.GetDateTime(ordUpdAt)
        };

        int ucOrd = -1;
        try { ucOrd = reader.GetOrdinal("UserCount"); } catch { }
        if (ucOrd >= 0 && !reader.IsDBNull(ucOrd))
            record.UserCount = reader.GetInt32(ucOrd);

        return record;
    }
}
