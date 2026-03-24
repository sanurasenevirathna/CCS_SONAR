using System.Data;
using System.Net;
using System.Net.Mail;
using System.Text.Json;
using CCS.PaymentAdvice.SP.Admin.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class EmailModuleService : IEmailModuleService
{
    private readonly string _connectionString;
    private readonly IOptionsMonitor<EmailSettings> _settingsMonitor;
    private readonly ILogger<EmailModuleService> _logger;

    public EmailModuleService(
        IConfiguration configuration,
        IOptionsMonitor<EmailSettings> settingsMonitor,
        ILogger<EmailModuleService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _settingsMonitor = settingsMonitor;
        _logger = logger;
    }

    public async Task<EmailDashboardViewModel> GetDashboardAsync()
    {
        var settings = _settingsMonitor.CurrentValue;

        return new EmailDashboardViewModel
        {
            Templates = await GetTemplatesAsync(),
            RecentOutbox = await GetOutboxAsync(),
            RecentLogs = await GetLogsAsync(),
            SimulationMode = settings.SimulationMode,
            QueueProcessorEnabled = settings.ProcessQueue
        };
    }

    public async Task<(bool Success, string Message)> QueueTestEmailAsync(EmailTestRequestViewModel model, string actor, CancellationToken cancellationToken = default)
    {
        try
        {
            var tokensJson = BuildTestTokensJson(model, actor);
            var emailId = await QueueFromTemplateAsync(model.TemplateCode, model.To, tokensJson, actor, cancellationToken);

            if (model.DispatchNow)
            {
                var result = await ProcessPendingEmailsAsync(actor, 1, cancellationToken);
                return (true, $"Email #{emailId} queued. Immediate dispatch processed {result.ProcessedCount} item(s) with {result.FailedCount} failure(s).");
            }

            return (true, $"Email #{emailId} queued successfully.");
        }
        catch (JsonException)
        {
            return (false, "Token JSON must be a valid JSON object.");
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Failed to queue test email.");
            return (false, "Failed to queue the email in SQL Server.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to queue test email.");
            return (false, "Failed to queue the test email.");
        }
    }

    public async Task<(int ProcessedCount, int FailedCount)> ProcessPendingEmailsAsync(string actor, int? maxBatchSize = null, CancellationToken cancellationToken = default)
    {
        var settings = _settingsMonitor.CurrentValue;
        var batchSize = Math.Max(1, maxBatchSize ?? settings.MaxBatchSize);
        var processedCount = 0;
        var failedCount = 0;

        for (var i = 0; i < batchSize; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var email = await ClaimNextEmailAsync(actor, cancellationToken);
            if (email == null)
                break;

            try
            {
                await DeliverEmailAsync(email, actor, cancellationToken);
                processedCount++;
            }
            catch (Exception ex)
            {
                failedCount++;
                _logger.LogError(ex, "Email dispatch failed for EmailId {EmailId}", email.EmailId);
                await MarkFailedAsync(email.EmailId, actor, Truncate(ex.Message, 1900), cancellationToken);
            }
        }

        return (processedCount, failedCount);
    }

    private async Task<List<EmailTemplateListItem>> GetTemplatesAsync()
    {
        var templates = new List<EmailTemplateListItem>();

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_EmailTemplate_Manage", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.NVarChar, 30) { Value = "LIST" });

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            templates.Add(new EmailTemplateListItem
            {
                TemplateId = reader.GetInt32(reader.GetOrdinal("TemplateId")),
                TemplateCode = reader.GetString(reader.GetOrdinal("TemplateCode")),
                Subject = reader.GetString(reader.GetOrdinal("Subject")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            });
        }

        return templates;
    }

    private async Task<List<EmailOutboxListItem>> GetOutboxAsync()
    {
        var outbox = new List<EmailOutboxListItem>();

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_EmailOutbox_Manage", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.NVarChar, 30) { Value = "LIST" });
        command.Parameters.Add(new SqlParameter("@Status", SqlDbType.NVarChar, 30) { Value = DBNull.Value });

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            outbox.Add(new EmailOutboxListItem
            {
                EmailId = reader.GetInt32(reader.GetOrdinal("EmailId")),
                TemplateCode = reader.IsDBNull(reader.GetOrdinal("TemplateCode")) ? string.Empty : reader.GetString(reader.GetOrdinal("TemplateCode")),
                ToAddresses = reader.GetString(reader.GetOrdinal("ToAddresses")),
                Subject = reader.GetString(reader.GetOrdinal("Subject")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                RetryCount = reader.GetInt32(reader.GetOrdinal("RetryCount")),
                MaxRetry = reader.GetInt32(reader.GetOrdinal("MaxRetry")),
                CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
                NextAttemptUtc = reader.IsDBNull(reader.GetOrdinal("NextAttemptUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("NextAttemptUtc")),
                SentAtUtc = reader.IsDBNull(reader.GetOrdinal("SentAtUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SentAtUtc")),
                LastError = reader.IsDBNull(reader.GetOrdinal("LastError")) ? null : reader.GetString(reader.GetOrdinal("LastError"))
            });
        }

        return outbox;
    }

    private async Task<List<EmailLogListItem>> GetLogsAsync()
    {
        var logs = new List<EmailLogListItem>();

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_GetEmailLogsRecent", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Top", SqlDbType.Int) { Value = 50 });

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            logs.Add(new EmailLogListItem
            {
                LogId = reader.GetInt32(reader.GetOrdinal("LogId")),
                EmailId = reader.GetInt32(reader.GetOrdinal("EmailId")),
                LogStatus = reader.GetString(reader.GetOrdinal("LogStatus")),
                Details = reader.IsDBNull(reader.GetOrdinal("Details")) ? null : reader.GetString(reader.GetOrdinal("Details")),
                AttemptNumber = reader.IsDBNull(reader.GetOrdinal("AttemptNumber")) ? null : reader.GetInt32(reader.GetOrdinal("AttemptNumber")),
                LoggedAtUtc = reader.GetDateTime(reader.GetOrdinal("LoggedAtUtc")),
                LoggedBy = reader.GetString(reader.GetOrdinal("LoggedBy")),
                TemplateCode = reader.IsDBNull(reader.GetOrdinal("TemplateCode")) ? string.Empty : reader.GetString(reader.GetOrdinal("TemplateCode")),
                ToAddresses = reader.GetString(reader.GetOrdinal("ToAddresses")),
                Subject = reader.GetString(reader.GetOrdinal("Subject")),
                EmailStatus = reader.GetString(reader.GetOrdinal("EmailStatus"))
            });
        }

        return logs;
    }

    private async Task<int> QueueFromTemplateAsync(string templateCode, string toAddress, string tokensJson, string actor, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_Email_QueueFromTemplate", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@TemplateCode", SqlDbType.NVarChar, 100) { Value = templateCode });
        command.Parameters.Add(new SqlParameter("@To", SqlDbType.NVarChar, 1000) { Value = toAddress.Trim() });
        command.Parameters.Add(new SqlParameter("@Cc", SqlDbType.NVarChar, 1000) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@Bcc", SqlDbType.NVarChar, 1000) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@TokensJson", SqlDbType.NVarChar, -1) { Value = tokensJson });
        command.Parameters.Add(new SqlParameter("@EntityType", SqlDbType.NVarChar, 100) { Value = "ADMIN_TEST" });
        command.Parameters.Add(new SqlParameter("@EntityId", SqlDbType.Int) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@Priority", SqlDbType.Int) { Value = 1 });
        command.Parameters.Add(new SqlParameter("@ScheduleDate", SqlDbType.DateTime2) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor });

        var emailIdParam = new SqlParameter("@EmailId", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(emailIdParam);

        await connection.OpenAsync(cancellationToken);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return emailIdParam.Value == DBNull.Value ? 0 : (int)emailIdParam.Value;
    }

    private async Task<EmailOutboxEnvelope?> ClaimNextEmailAsync(string actor, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_EmailOutbox_Manage", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.NVarChar, 30) { Value = "GETNEXT" });
        command.Parameters.Add(new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor });

        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new EmailOutboxEnvelope
        {
            EmailId = reader.GetInt32(reader.GetOrdinal("EmailId")),
            TemplateCode = reader.IsDBNull(reader.GetOrdinal("TemplateCode")) ? string.Empty : reader.GetString(reader.GetOrdinal("TemplateCode")),
            TokensJson = reader.IsDBNull(reader.GetOrdinal("TokensJson")) ? null : reader.GetString(reader.GetOrdinal("TokensJson")),
            ToAddresses = reader.GetString(reader.GetOrdinal("ToAddresses")),
            CcAddresses = reader.IsDBNull(reader.GetOrdinal("CcAddresses")) ? null : reader.GetString(reader.GetOrdinal("CcAddresses")),
            BccAddresses = reader.IsDBNull(reader.GetOrdinal("BccAddresses")) ? null : reader.GetString(reader.GetOrdinal("BccAddresses")),
            Subject = reader.GetString(reader.GetOrdinal("Subject")),
            BodyHtml = reader.GetString(reader.GetOrdinal("BodyHtml"))
        };
    }

    private async Task DeliverEmailAsync(EmailOutboxEnvelope email, string actor, CancellationToken cancellationToken)
    {
        var settings = _settingsMonitor.CurrentValue;
        var renderedSubject = RenderTokens(email.Subject, email.TokensJson);
        var renderedBody = RenderTokens(email.BodyHtml, email.TokensJson);

        if (settings.SimulationMode)
        {
            await MarkSentAsync(email.EmailId, actor, $"Simulated delivery to {email.ToAddresses}.", cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.FromAddress) || string.IsNullOrWhiteSpace(settings.Smtp.Host))
        {
            throw new InvalidOperationException("SMTP settings are incomplete. Configure Email:FromAddress and Email:Smtp:Host or keep SimulationMode=true.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(settings.FromAddress, settings.FromName),
            Subject = renderedSubject,
            Body = renderedBody,
            IsBodyHtml = true
        };

        AddRecipients(message.To, email.ToAddresses);
        AddRecipients(message.CC, email.CcAddresses);
        AddRecipients(message.Bcc, email.BccAddresses);

        if (message.To.Count == 0)
            throw new InvalidOperationException("No valid recipients were resolved for the queued email.");

        using var client = new SmtpClient(settings.Smtp.Host, settings.Smtp.Port)
        {
            EnableSsl = settings.Smtp.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(settings.Smtp.Username))
        {
            client.Credentials = new NetworkCredential(settings.Smtp.Username, ResolveSmtpPassword(settings.Smtp));
        }

        await client.SendMailAsync(message);
        await MarkSentAsync(email.EmailId, actor, $"SMTP delivery succeeded to {email.ToAddresses}.", cancellationToken);
    }

    private async Task MarkSentAsync(int emailId, string actor, string detail, CancellationToken cancellationToken)
    {
        await ExecuteStatusUpdateAsync("MARK_SENT", emailId, actor, detail, cancellationToken);
    }

    private async Task MarkFailedAsync(int emailId, string actor, string detail, CancellationToken cancellationToken)
    {
        await ExecuteStatusUpdateAsync("MARK_FAILED", emailId, actor, detail, cancellationToken);
    }

    private async Task ExecuteStatusUpdateAsync(string action, int emailId, string actor, string detail, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("sp_EmailOutbox_Manage", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new SqlParameter("@Action", SqlDbType.NVarChar, 30) { Value = action });
        command.Parameters.Add(new SqlParameter("@EmailId", SqlDbType.Int) { Value = emailId, Direction = ParameterDirection.InputOutput });
        command.Parameters.Add(new SqlParameter("@LastError", SqlDbType.NVarChar, 2000) { Value = Truncate(detail, 1900) });
        command.Parameters.Add(new SqlParameter("@Actor", SqlDbType.NVarChar, 50) { Value = actor });

        await connection.OpenAsync(cancellationToken);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddRecipients(MailAddressCollection collection, string? addresses)
    {
        if (string.IsNullOrWhiteSpace(addresses))
            return;

        foreach (var address in addresses
                     .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            collection.Add(address);
        }
    }

    private static string BuildTestTokensJson(EmailTestRequestViewModel model, string actor)
    {
        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ApplicationName"] = "CCS Payment Advice",
            ["RequestedBy"] = actor,
            ["QueuedAt"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
            ["Note"] = string.IsNullOrWhiteSpace(model.Note) ? "No note provided." : model.Note.Trim(),
            ["Recipient"] = model.To.Trim()
        };

        if (!string.IsNullOrWhiteSpace(model.TokensJson))
        {
            using var document = JsonDocument.Parse(model.TokensJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException("TokensJson must be an object.");

            foreach (var property in document.RootElement.EnumerateObject())
            {
                tokens[property.Name] = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? string.Empty
                    : property.Value.ToString();
            }
        }

        return JsonSerializer.Serialize(tokens);
    }

    private static string RenderTokens(string template, string? tokensJson)
    {
        if (string.IsNullOrWhiteSpace(template) || string.IsNullOrWhiteSpace(tokensJson))
            return template;

        using var document = JsonDocument.Parse(tokensJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            return template;

        var output = template;
        foreach (var property in document.RootElement.EnumerateObject())
        {
            var value = property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString() ?? string.Empty
                : property.Value.ToString();

            output = output.Replace($"{{{{{property.Name}}}}}", value, StringComparison.OrdinalIgnoreCase);
        }

        return output;
    }

    private static string ResolveSmtpPassword(EmailSmtpSettings smtpSettings)
    {
        if (!string.IsNullOrWhiteSpace(smtpSettings.PasswordEnvVar))
        {
            var envPassword = Environment.GetEnvironmentVariable(smtpSettings.PasswordEnvVar);
            if (!string.IsNullOrWhiteSpace(envPassword))
                return envPassword;
        }

        return smtpSettings.Password;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;

        return value[..maxLength];
    }

    private sealed class EmailOutboxEnvelope
    {
        public int EmailId { get; set; }
        public string TemplateCode { get; set; } = string.Empty;
        public string? TokensJson { get; set; }
        public string ToAddresses { get; set; } = string.Empty;
        public string? CcAddresses { get; set; }
        public string? BccAddresses { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string BodyHtml { get; set; } = string.Empty;
    }
}
