using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class AdminUserService : IAdminUserService
{
    private readonly string _connectionString;

    public AdminUserService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<AdminUserSearchViewModel> SearchAsync(AdminUserSearchViewModel query)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAdminUsersPaged", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@SearchTerm", SqlDbType.NVarChar, 100) { Value = string.IsNullOrEmpty(query.SearchTerm) ? DBNull.Value : query.SearchTerm });
        command.Parameters.Add(new SqlParameter("@Page", SqlDbType.Int) { Value = Math.Max(1, query.Page) });
        command.Parameters.Add(new SqlParameter("@PageSize", SqlDbType.Int) { Value = Math.Max(1, query.PageSize) });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<AdminUserRecord>();
        int totalCount = 0;

        while (await reader.ReadAsync())
        {
            results.Add(new AdminUserRecord
            {
                Id              = reader.GetInt32(reader.GetOrdinal("Id")),
                Username        = reader.GetString(reader.GetOrdinal("Username")),
                Email           = reader.GetString(reader.GetOrdinal("Email")),
                EmpNo           = reader.IsDBNull(reader.GetOrdinal("EmpNo"))           ? null : reader.GetString(reader.GetOrdinal("EmpNo")),
                DisplayName     = reader.IsDBNull(reader.GetOrdinal("DisplayName"))     ? null : reader.GetString(reader.GetOrdinal("DisplayName")),
                FirstName       = reader.IsDBNull(reader.GetOrdinal("FirstName"))       ? null : reader.GetString(reader.GetOrdinal("FirstName")),
                LastName        = reader.IsDBNull(reader.GetOrdinal("LastName"))        ? null : reader.GetString(reader.GetOrdinal("LastName")),
                UnitId          = reader.IsDBNull(reader.GetOrdinal("UnitId"))          ? null : reader.GetInt32(reader.GetOrdinal("UnitId")),
                UnitName        = reader.IsDBNull(reader.GetOrdinal("UnitName"))        ? null : reader.GetString(reader.GetOrdinal("UnitName")),
                DesignationId   = reader.IsDBNull(reader.GetOrdinal("DesignationId"))   ? null : reader.GetInt32(reader.GetOrdinal("DesignationId")),
                DesignationName = reader.IsDBNull(reader.GetOrdinal("DesignationName")) ? null : reader.GetString(reader.GetOrdinal("DesignationName")),
                RoleId          = reader.IsDBNull(reader.GetOrdinal("RoleId"))          ? null : reader.GetInt32(reader.GetOrdinal("RoleId")),
                RoleName        = reader.GetString(reader.GetOrdinal("RoleName")),
                IsActive        = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                LastLoginUtc    = reader.IsDBNull(reader.GetOrdinal("LastLoginUtc"))    ? null : reader.GetDateTime(reader.GetOrdinal("LastLoginUtc")),
                CreatedAtUtc    = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
                UpdatedAtUtc    = reader.IsDBNull(reader.GetOrdinal("UpdatedAtUtc"))    ? null : reader.GetDateTime(reader.GetOrdinal("UpdatedAtUtc")),
                CredentialId         = reader.IsDBNull(reader.GetOrdinal("CredentialId"))          ? null : reader.GetInt32(reader.GetOrdinal("CredentialId")),
                HasCredential        = reader.GetBoolean(reader.GetOrdinal("HasCredential")),
                CredentialIsActive   = reader.GetBoolean(reader.GetOrdinal("CredentialIsActive")),
                IsActivated          = reader.GetBoolean(reader.GetOrdinal("IsActivated")),
                MustChangePassword   = reader.GetBoolean(reader.GetOrdinal("MustChangePassword")),
                FailedAttempts       = reader.GetInt32(reader.GetOrdinal("FailedAttempts")),
                LockedUntilUtc       = reader.IsDBNull(reader.GetOrdinal("LockedUntilUtc"))        ? null : reader.GetDateTime(reader.GetOrdinal("LockedUntilUtc")),
                IsLocked             = reader.GetBoolean(reader.GetOrdinal("IsLocked")),
                PasswordChangedAtUtc = reader.IsDBNull(reader.GetOrdinal("PasswordChangedAtUtc"))  ? null : reader.GetDateTime(reader.GetOrdinal("PasswordChangedAtUtc")),
                TotalCount           = reader.GetInt32(reader.GetOrdinal("TotalCount"))
            });
            totalCount = results.Last().TotalCount;
        }

        query.Results = results;
        query.TotalRecords = totalCount;
        return query;
    }

    public async Task<(bool Success, string Message, int UserId)> CreateAsync(CreateAdminUserViewModel model, string performedBy)
    {
        string normalizedUsername = model.Username.Trim().ToLowerInvariant();

        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_CreateAdminUser", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Username",      SqlDbType.NVarChar, 50)  { Value = normalizedUsername });
        command.Parameters.Add(new SqlParameter("@Email",         SqlDbType.NVarChar, 100) { Value = model.Email.Trim() });
        command.Parameters.Add(new SqlParameter("@Role",          SqlDbType.NVarChar, 50)  { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@RoleId",        SqlDbType.Int)           { Value = model.RoleId });
        command.Parameters.Add(new SqlParameter("@EmpNo",         SqlDbType.NVarChar, 20)  { Value = string.IsNullOrWhiteSpace(model.EmpNo) ? DBNull.Value : (object)model.EmpNo.Trim().ToUpperInvariant() });
        command.Parameters.Add(new SqlParameter("@DisplayName",   SqlDbType.NVarChar, 150) { Value = string.IsNullOrWhiteSpace(model.DisplayName) ? DBNull.Value : (object)model.DisplayName.Trim() });
        command.Parameters.Add(new SqlParameter("@FirstName",     SqlDbType.NVarChar, 100) { Value = string.IsNullOrWhiteSpace(model.FirstName) ? DBNull.Value : (object)model.FirstName.Trim() });
        command.Parameters.Add(new SqlParameter("@LastName",      SqlDbType.NVarChar, 100) { Value = string.IsNullOrWhiteSpace(model.LastName) ? DBNull.Value : (object)model.LastName.Trim() });
        command.Parameters.Add(new SqlParameter("@UnitId",        SqlDbType.Int)           { Value = model.UnitId.HasValue ? (object)model.UnitId.Value : DBNull.Value });
        command.Parameters.Add(new SqlParameter("@DesignationId", SqlDbType.Int)           { Value = model.DesignationId.HasValue ? (object)model.DesignationId.Value : DBNull.Value });
        command.Parameters.Add(new SqlParameter("@CreatedBy",     SqlDbType.NVarChar, 50)  { Value = performedBy });

        var statusCodeParam = new SqlParameter("@ReturnStatusCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var messageParam    = new SqlParameter("@ReturnMessage", SqlDbType.NVarChar, 255)  { Direction = ParameterDirection.Output };
        command.Parameters.Add(statusCodeParam);
        command.Parameters.Add(messageParam);

        try
        {
            await connection.OpenAsync();
            await command.ExecuteNonQueryAsync();

            int statusCode = (int)statusCodeParam.Value;
            string message = messageParam.Value as string ?? string.Empty;

            if (statusCode != 0)
                return (false, message, 0);

            int userId = 0;
            int.TryParse(message.Split('=').LastOrDefault(), out userId);
            return (true, message, userId);
        }
        catch (SqlException ex)
        {
            return (false, "A database error occurred: " + ex.Message, 0);
        }
    }

    public async Task<EditAdminUserViewModel?> GetForEditAsync(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAdminUserById", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(new SqlParameter("@Id", SqlDbType.Int) { Value = id });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new EditAdminUserViewModel
        {
            Id              = reader.GetInt32(reader.GetOrdinal("Id")),
            Username        = reader.GetString(reader.GetOrdinal("Username")),
            Email           = reader.GetString(reader.GetOrdinal("Email")),
            EmpNo           = reader.IsDBNull(reader.GetOrdinal("EmpNo"))           ? null : reader.GetString(reader.GetOrdinal("EmpNo")),
            DisplayName     = reader.IsDBNull(reader.GetOrdinal("DisplayName"))     ? null : reader.GetString(reader.GetOrdinal("DisplayName")),
            FirstName       = reader.IsDBNull(reader.GetOrdinal("FirstName"))       ? null : reader.GetString(reader.GetOrdinal("FirstName")),
            LastName        = reader.IsDBNull(reader.GetOrdinal("LastName"))        ? null : reader.GetString(reader.GetOrdinal("LastName")),
            UnitId          = reader.IsDBNull(reader.GetOrdinal("UnitId"))          ? null : reader.GetInt32(reader.GetOrdinal("UnitId")),
            DesignationId   = reader.IsDBNull(reader.GetOrdinal("DesignationId"))   ? null : reader.GetInt32(reader.GetOrdinal("DesignationId")),
            RoleId          = reader.IsDBNull(reader.GetOrdinal("RoleId")) ? 0 : reader.GetInt32(reader.GetOrdinal("RoleId")),
            IsActive        = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            LastLoginUtc    = reader.IsDBNull(reader.GetOrdinal("LastLoginUtc"))    ? null : reader.GetDateTime(reader.GetOrdinal("LastLoginUtc")),
            CreatedAtUtc    = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
            HasCredential        = reader.GetBoolean(reader.GetOrdinal("HasCredential")),
            CredentialIsActive   = reader.GetBoolean(reader.GetOrdinal("CredentialIsActive")),
            IsActivated          = reader.GetBoolean(reader.GetOrdinal("IsActivated")),
            MustChangePassword   = reader.GetBoolean(reader.GetOrdinal("MustChangePassword")),
            FailedAttempts       = reader.GetInt32(reader.GetOrdinal("FailedAttempts")),
            LockedUntilUtc       = reader.IsDBNull(reader.GetOrdinal("LockedUntilUtc"))       ? null : reader.GetDateTime(reader.GetOrdinal("LockedUntilUtc")),
            IsLocked             = reader.GetBoolean(reader.GetOrdinal("IsLocked")),
            PasswordChangedAtUtc = reader.IsDBNull(reader.GetOrdinal("PasswordChangedAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("PasswordChangedAtUtc"))
        };
    }

    public async Task<(bool Success, string Message)> UpdateAsync(EditAdminUserViewModel model, string performedBy)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_UpdateAdminUser", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Id",            SqlDbType.Int)           { Value = model.Id });
        command.Parameters.Add(new SqlParameter("@Email",         SqlDbType.NVarChar, 100) { Value = model.Email.Trim() });
        command.Parameters.Add(new SqlParameter("@Role",          SqlDbType.NVarChar, 50)  { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@RoleId",        SqlDbType.Int)           { Value = model.RoleId });
        command.Parameters.Add(new SqlParameter("@IsActive",      SqlDbType.Bit)           { Value = model.IsActive });
        command.Parameters.Add(new SqlParameter("@UpdatedBy",     SqlDbType.NVarChar, 50)  { Value = performedBy });
        command.Parameters.Add(new SqlParameter("@PasswordHash",  SqlDbType.NVarChar, 256) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@EmpNo",         SqlDbType.NVarChar, 20)  { Value = string.IsNullOrWhiteSpace(model.EmpNo) ? DBNull.Value : (object)model.EmpNo.Trim().ToUpperInvariant() });
        command.Parameters.Add(new SqlParameter("@DisplayName",   SqlDbType.NVarChar, 150) { Value = string.IsNullOrWhiteSpace(model.DisplayName) ? DBNull.Value : (object)model.DisplayName.Trim() });
        command.Parameters.Add(new SqlParameter("@FirstName",     SqlDbType.NVarChar, 100) { Value = string.IsNullOrWhiteSpace(model.FirstName) ? DBNull.Value : (object)model.FirstName.Trim() });
        command.Parameters.Add(new SqlParameter("@LastName",      SqlDbType.NVarChar, 100) { Value = string.IsNullOrWhiteSpace(model.LastName) ? DBNull.Value : (object)model.LastName.Trim() });
        command.Parameters.Add(new SqlParameter("@UnitId",        SqlDbType.Int)           { Value = model.UnitId.HasValue ? (object)model.UnitId.Value : DBNull.Value });
        command.Parameters.Add(new SqlParameter("@DesignationId", SqlDbType.Int)           { Value = model.DesignationId.HasValue ? (object)model.DesignationId.Value : DBNull.Value });

        var statusCodeParam = new SqlParameter("@ReturnStatusCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var messageParam    = new SqlParameter("@ReturnMessage", SqlDbType.NVarChar, 255)  { Direction = ParameterDirection.Output };
        command.Parameters.Add(statusCodeParam);
        command.Parameters.Add(messageParam);

        try
        {
            await connection.OpenAsync();
            await command.ExecuteNonQueryAsync();

            int statusCode = statusCodeParam.Value == DBNull.Value ? -1 : (int)statusCodeParam.Value;
            string message = messageParam.Value == DBNull.Value ? "Failed to update user." : (string)messageParam.Value;
            return (statusCode == 0, message);
        }
        catch (SqlException ex)
        {
            return (false, "A database error occurred: " + ex.Message);
        }
    }
}
