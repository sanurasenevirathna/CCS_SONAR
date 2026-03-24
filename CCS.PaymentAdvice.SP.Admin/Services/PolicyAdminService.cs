using System.Data;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class PolicyAdminService : IPolicyAdminService
{
    private readonly string _connectionString;
    public PolicyAdminService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<PolicySearchViewModel> SearchAsync(PolicySearchViewModel query)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetAllPolicies", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@SearchTerm", SqlDbType.NVarChar, 100) { Value = string.IsNullOrEmpty(query.SearchTerm) ? DBNull.Value : query.SearchTerm });
        command.Parameters.Add(new SqlParameter("@Page", SqlDbType.Int) { Value = Math.Max(1, query.Page) });
        command.Parameters.Add(new SqlParameter("@PageSize", SqlDbType.Int) { Value = Math.Max(1, query.PageSize) });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        var results = new List<PolicyAdminRecord>();
        int totalCount = 0;

        while (await reader.ReadAsync())
        {
            results.Add(new PolicyAdminRecord
            {
                PolicyNumber = reader.GetString(reader.GetOrdinal("PolicyNumber")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                ContactNumber = reader.IsDBNull(reader.GetOrdinal("ContactNumber")) ? null : reader.GetString(reader.GetOrdinal("ContactNumber")),
                TotalCount = reader.GetInt32(reader.GetOrdinal("TotalCount"))
            });
            totalCount = results.Last().TotalCount;
        }

        query.Results = results;
        query.TotalRecords = totalCount;
        return query;
    }

    public async Task<PolicyAdminRecord?> GetByIdAsync(string policyNumber)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_GetPolicyById", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@PolicyNumber", SqlDbType.NVarChar, 20) { Value = policyNumber });

        await connection.OpenAsync();
        using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new PolicyAdminRecord
            {
                PolicyNumber = reader.GetString(reader.GetOrdinal("PolicyNumber")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                ContactNumber = reader.IsDBNull(reader.GetOrdinal("ContactNumber")) ? null : reader.GetString(reader.GetOrdinal("ContactNumber"))
            };
        }

        return null;
    }

    public async Task<(bool Success, string Message)> CreateAsync(CreatePolicyViewModel model, string performedBy)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_CreatePolicy", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@PolicyNumber", SqlDbType.NVarChar, 20) { Value = model.PolicyNumber });
        command.Parameters.Add(new SqlParameter("@ContactNumber", SqlDbType.NVarChar, 20) { Value = string.IsNullOrEmpty(model.ContactNumber) ? DBNull.Value : model.ContactNumber });
        command.Parameters.Add(new SqlParameter("@CreatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        await connection.OpenAsync();
        
        try
        {
            await command.ExecuteNonQueryAsync();
            return (true, "Policy Created Successfully");
        }
        catch (SqlException ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Success, string Message)> UpdateAsync(EditPolicyViewModel model, string performedBy)
    {
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand("sp_UpdatePolicy", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@PolicyNumber", SqlDbType.NVarChar, 20) { Value = model.PolicyNumber });
        command.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });
        command.Parameters.Add(new SqlParameter("@ContactNumber", SqlDbType.NVarChar, 20) { Value = string.IsNullOrEmpty(model.ContactNumber) ? DBNull.Value : model.ContactNumber });
        command.Parameters.Add(new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 50) { Value = performedBy });

        await connection.OpenAsync();
        
        try
        {
            await command.ExecuteNonQueryAsync();
            return (true, "Policy Updated Successfully");
        }
        catch (SqlException ex)
        {
            return (false, ex.Message);
        }
    }
}
