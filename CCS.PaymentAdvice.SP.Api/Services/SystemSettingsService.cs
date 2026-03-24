using System.Data;
using CCS.PaymentAdvice.SP.Api.Settings;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Services;

public class SystemSettingsService : ISystemSettingsService
{
    private readonly string _connectionString;
    private readonly ApiGatewaySettings _fallback;
    private readonly ILogger<SystemSettingsService> _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private ApiGatewaySettings? _cached;
    private Dictionary<string, string>? _cachedAllSettings;
    private DateTime _cacheExpiry = DateTime.MinValue;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    public SystemSettingsService(
        IConfiguration configuration,
        IOptions<ApiGatewaySettings> fallbackOptions,
        ILogger<SystemSettingsService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _fallback = fallbackOptions.Value;
        _logger = logger;
    }

    public async Task<ApiGatewaySettings> GetGatewayConfigAsync()
    {
        return await LoadFromDatabaseAsync(forceRefresh: true);
    }

    public async Task<bool> IsSecurityEnabledAsync()
    {
        var allSettings = await LoadAllSettingsAsync(forceRefresh: true);
        if (allSettings.TryGetValue("Security:Enabled", out var value))
            return !bool.TryParse(value, out var b) || b; // Default true if parse fails
        return true; // Secure by default
    }

    public void InvalidateCache()
    {
        _cached = null;
        _cachedAllSettings = null;
        _cacheExpiry = DateTime.MinValue;
    }

    private async Task<Dictionary<string, string>> LoadAllSettingsAsync(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedAllSettings != null && DateTime.UtcNow < _cacheExpiry)
            return _cachedAllSettings;

        await _semaphore.WaitAsync();
        try
        {
            if (!forceRefresh && _cachedAllSettings != null && DateTime.UtcNow < _cacheExpiry)
                return _cachedAllSettings;

            var dbSettings = new Dictionary<string, string>();

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_GetAllSystemSettings", conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var key = reader.GetString(reader.GetOrdinal("SettingKey"));
                var value = reader.GetString(reader.GetOrdinal("SettingValue"));
                dbSettings[key] = value;
            }

            _cachedAllSettings = dbSettings;
            _cached = null;
            _cacheExpiry = DateTime.UtcNow.Add(CacheDuration);
            return dbSettings;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load system settings from DB");
            return new Dictionary<string, string>();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<ApiGatewaySettings> LoadFromDatabaseAsync(bool forceRefresh = false)
    {
        var dbSettings = await LoadAllSettingsAsync(forceRefresh);

        if (dbSettings.Count == 0)
        {
            _logger.LogDebug("No system settings found in DB, using appsettings fallback");
            return _fallback;
        }

        var settings = new ApiGatewaySettings
        {
            TrustedHeaderName = dbSettings.TryGetValue("Gateway:TrustedHeaderName", out var headerName)
                ? headerName : _fallback.TrustedHeaderName,
            TrustedHeaderValue = dbSettings.TryGetValue("Gateway:TrustedHeaderValue", out var headerValue)
                ? headerValue : _fallback.TrustedHeaderValue,
            InstitutionIdHeaderName = _fallback.InstitutionIdHeaderName
        };

        if (!forceRefresh)
        {
            _cached = settings;
        }

        return settings;
    }
}
