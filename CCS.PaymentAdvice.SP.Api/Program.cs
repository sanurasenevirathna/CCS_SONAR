using System.Reflection;
using System.Text.Json;
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.DTOs;
using CCS.PaymentAdvice.SP.Api.Health;
using CCS.PaymentAdvice.SP.Api.Logging;
using CCS.PaymentAdvice.SP.Api.Middleware;
using CCS.PaymentAdvice.SP.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Serilog;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using CCS.PaymentAdvice.SP.Api.Settings;
using Microsoft.OpenApi.Models;
// ── Bootstrap Serilog early (before host is built) ──
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(new ConfigurationBuilder()
        .AddJsonFile("appsettings.json", optional: false)
        .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", optional: true)
        .AddEnvironmentVariables()
        .Build())
    .Enrich.FromLogContext()
    .CreateLogger();

try
{
    Log.Information("Starting CCS Payment Advice SP API");

    var builder = WebApplication.CreateBuilder(args);

    // Replace default logging with Serilog
    builder.Host.UseSerilog();

    // ── HttpContext accessor (needed by trace logger for CorrelationId) ──
    builder.Services.AddHttpContextAccessor();

    // --- Services ---

    // No EF/DbContext — use ADO.NET repository with stored procedures
    builder.Services.AddScoped<IPaymentAdviceRepository, PaymentAdviceRepository>();
    builder.Services.AddScoped<IAuthRepository, AuthRepository>();
    builder.Services.AddScoped<IPaymentAdviceService, PaymentAdviceService>();
    builder.Services.AddScoped<IAuthService, AuthService>();

    builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
    builder.Services.Configure<ApiGatewaySettings>(builder.Configuration.GetSection(ApiGatewaySettings.SectionName));
    builder.Services.AddSingleton<ISystemSettingsService, SystemSettingsService>();

    // ── Trace logging settings + per-transaction trace logger ──
    builder.Services.Configure<TraceLogSettings>(builder.Configuration.GetSection(TraceLogSettings.SectionName));
    builder.Services.AddScoped<IPaymentAdviceTraceLogger, PaymentAdviceTraceLogger>();

    // ── SMS settings + sender ──
    builder.Services.Configure<SmsSettings>(builder.Configuration.GetSection(SmsSettings.SectionName));
    builder.Services.AddHttpClient<ISmsSender, SmsSender>((sp, client) =>
    {
        var smsSettings = builder.Configuration.GetSection(SmsSettings.SectionName).Get<SmsSettings>()!;
        if (!string.IsNullOrWhiteSpace(smsSettings.BaseUrl))
        {
            client.BaseAddress = new Uri(smsSettings.BaseUrl);
        }
        client.Timeout = TimeSpan.FromSeconds(smsSettings.TimeoutSeconds);
    });

    // ── Health checks ──
    builder.Services
        .AddHealthChecks()
        .AddSqlServer(
            builder.Configuration.GetConnectionString("DefaultConnection")!,
            name: "sqlserver",
            failureStatus: HealthStatus.Unhealthy,
            tags: new[] { "ready" })
        .AddCheck<TraceLogFolderHealthCheck>(
            "trace-log-folder",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "ready" });

    builder.Services.AddControllers()
        .ConfigureApiBehaviorOptions(options =>
        {
            // Customize model validation error response to match our ErrorResponse format.
            options.InvalidModelStateResponseFactory = context =>
            {
                var messages = context.ModelState
                    .Where(e => e.Value?.Errors.Count > 0)
                    .SelectMany(e => e.Value!.Errors.Select(err =>
                    {
                        // Produce user-friendly messages for common deserialization errors
                        if (err.Exception is JsonException jsonEx)
                        {
                            if (jsonEx.Path?.Contains("amount") == true)
                                return "amount must be a valid decimal number greater than 0.";
                            if (jsonEx.Path?.Contains("txn_date") == true)
                                return "txn_date must be ISO-8601 date-time with timezone, e.g. 2025-02-03T10:00:00Z";
                            return $"Invalid value at {jsonEx.Path}.";
                        }
                        return string.IsNullOrWhiteSpace(err.ErrorMessage)
                            ? "Invalid request value."
                            : err.ErrorMessage;
                    }))
                    .ToList();

                var error = new ErrorResponse
                {
                    Status = "REJECTED",
                    Message = string.Join(" ", messages),
                    Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                };

                return new BadRequestObjectResult(error);
            };
        });

    // ── API versioning ──
    builder.Services
        .AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
        })
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
    builder.Services.AddSwaggerGen(options =>
    {
        // Include XML comments for Swagger examples
        var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath))
            options.IncludeXmlComments(xmlPath);

        // ── Bearer token support in Swagger UI ──
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Description = "JWT Authorization header using the Bearer scheme.\n\nEnter your token from the /auth/token endpoint.\n\nExample: \"eyJhbGciOi...\"",
            Name = "Authorization",
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        });

        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    // ── Forwarded headers (gateway / reverse proxy support) ──
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });

    // ── CORS placeholder (disabled by default — enable via configuration) ──
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowConfigured", policy =>
        {
            var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
            if (origins is { Length: > 0 })
            {
                policy.WithOrigins(origins)
                    .AllowAnyMethod()
                    .AllowAnyHeader();
            }
        });
    });

    // ── Authentication & Authorization ──
    var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>();
    var gatewaySettings = builder.Configuration.GetSection(ApiGatewaySettings.SectionName).Get<ApiGatewaySettings>()
                          ?? new ApiGatewaySettings();

    // ── Fail fast if JWT configuration is missing or incomplete ──
    if (jwtSettings is null)
        throw new InvalidOperationException("JwtSettings configuration section is missing. Cannot start the API without JWT configuration.");

    // Allow env var override for JWT SecretKey (fixes hardcoding issue)
    var envSecretKey = Environment.GetEnvironmentVariable("CCS_JWT_SECRET_KEY");
    if (!string.IsNullOrWhiteSpace(envSecretKey))
    {
        jwtSettings.SecretKey = envSecretKey;
        Log.Information("JWT SecretKey overridden from CCS_JWT_SECRET_KEY environment variable");
    }

    if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey))
        throw new InvalidOperationException("JwtSettings:SecretKey is not configured. Cannot start the API without a signing key.");
    if (string.IsNullOrWhiteSpace(jwtSettings.Issuer))
        throw new InvalidOperationException("JwtSettings:Issuer is not configured.");
    if (string.IsNullOrWhiteSpace(jwtSettings.Audience))
        throw new InvalidOperationException("JwtSettings:Audience is not configured.");

    builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = "DynamicAuth";
            options.DefaultChallengeScheme = "DynamicAuth";
        })
        .AddPolicyScheme("DynamicAuth", "Dynamic JWT/Gateway Auth", options =>
        {
            options.ForwardDefaultSelector = context =>
            {
                if (!SecurityRuntimeContextMiddleware.ResolveSecurityEnabled(context))
                    return OpenAccessAuthHandler.SchemeName;

                var runtimeGatewayConfig = SecurityRuntimeContextMiddleware.ResolveGatewayConfig(context) ?? gatewaySettings;
                if (!string.IsNullOrWhiteSpace(runtimeGatewayConfig.TrustedHeaderValue)
                    && context.Request.Headers.ContainsKey(runtimeGatewayConfig.TrustedHeaderName))
                {
                    return StrictApiGatewayAuthHandler.SchemeName;
                }

                return JwtBearerDefaults.AuthenticationScheme;
            };
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false; // Dev environment friendly
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings!.SecretKey)),
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            // Custom Challenge to return uniform ErrorResponse on 401 and 403
            options.Events = new JwtBearerEvents
            {
                OnChallenge = context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    var error = new ErrorResponse
                    {
                        Status = "UNAUTHORIZED",
                        Message = "You are not authorized to access this resource. Please provide a valid Bearer token.",
                        Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                    };
                    return context.Response.WriteAsJsonAsync(error);
                },
                OnForbidden = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    var error = new ErrorResponse
                    {
                        Status = "FORBIDDEN",
                        Message = "You do not have permission to access this resource.",
                        Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                    };
                    return context.Response.WriteAsJsonAsync(error);
                }
            };
        })
        .AddScheme<AuthenticationSchemeOptions, OpenAccessAuthHandler>(
            OpenAccessAuthHandler.SchemeName, null)
        .AddScheme<AuthenticationSchemeOptions, StrictApiGatewayAuthHandler>(
            StrictApiGatewayAuthHandler.SchemeName, null);

    var app = builder.Build();

    // --- Middleware pipeline ---

    // 1) Forwarded headers — MUST be first so all downstream middleware sees correct client IP / scheme
    app.UseForwardedHeaders();

    // 2) Global exception handler — catches unhandled exceptions and returns JSON 500
    app.UseMiddleware<GlobalExceptionHandler>();

    // 3) Correlation ID — reads/generates X-Correlation-Id and pushes into Serilog LogContext
    app.UseMiddleware<CorrelationIdMiddleware>();

    // 4) Serilog request logging — enriched with CorrelationId, ClientIP, StatusCode via LogContext
    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("ClientIP", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
            diagnosticContext.Set("CorrelationId",
                httpContext.Items["CorrelationId"]?.ToString() ?? "none");
            diagnosticContext.Set("InstitutionId",
                httpContext.User?.FindFirst("institution_id")?.Value ?? "anonymous");
        };
    });

    if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            // Build one Swagger endpoint per discovered API version
            var descriptions = app.DescribeApiVersions();
            foreach (var desc in descriptions)
            {
                var url = $"/swagger/{desc.GroupName}/swagger.json";
                var name = $"CCS Payment Advice SP API {desc.GroupName}";
                options.SwaggerEndpoint(url, name);
            }
        });
    }

    // 5) HTTPS redirection — only in Development to avoid redirect loops behind TLS-terminating gateways
    if (app.Environment.IsDevelopment())
    {
        app.UseHttpsRedirection();
    }

    // 6) CORS — only active when Cors:AllowedOrigins is configured
    app.UseCors("AllowConfigured");

    // SecurityEnabled check — when false, bypasses auth for all API endpoints
    app.UseMiddleware<SecurityRuntimeContextMiddleware>();

    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    // ── Health check endpoints ──
    app.MapHealthChecks("/ccs/health/live", new HealthCheckOptions
    {
        // Liveness: confirms the API process is running — no dependency checks
        Predicate = _ => false,
        ResponseWriter = WriteHealthResponse
    });

    app.MapHealthChecks("/ccs/health/ready", new HealthCheckOptions
    {
        // Readiness: checks SQL Server + trace log folder
        Predicate = check => check.Tags.Contains("ready"),
        ResponseWriter = WriteHealthResponse
    });

    // Ensure trace log base folder exists on startup
    var traceSettings = builder.Configuration.GetSection(TraceLogSettings.SectionName).Get<TraceLogSettings>();
    if (traceSettings?.EnablePerTransactionFiles == true)
    {
        Directory.CreateDirectory(traceSettings.BaseFolder);
        Log.Information("Trace log folder: {Folder}", traceSettings.BaseFolder);
    }

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

// ── Health check JSON response writer ──

static async Task WriteHealthResponse(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";

    var result = new
    {
        status = report.Status.ToString(),
        checks = report.Entries.Select(e => new
        {
            name = e.Key,
            status = e.Value.Status.ToString(),
            description = e.Value.Description ?? string.Empty,
            duration = e.Value.Duration.TotalMilliseconds.ToString("F1") + "ms"
        }),
        totalDuration = report.TotalDuration.TotalMilliseconds.ToString("F1") + "ms"
    };

    await context.Response.WriteAsJsonAsync(result);
}

// ── Swagger configuration for versioned API ──

/// <summary>
/// Configures Swagger/OpenAPI documents for each discovered API version.
/// </summary>
public class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
        => _provider = provider;

    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in _provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new Microsoft.OpenApi.Models.OpenApiInfo
            {
                Title = "CCS Payment Advice SP API",
                Version = description.ApiVersion.ToString(),
                Description = description.IsDeprecated
                    ? "Payment Advice SP endpoints for CCS — this API version has been deprecated."
                    : "Payment Advice SP endpoints for CCS — uses stored procedures exclusively, no ORM."
            });
        }
    }
}

// ── Marker class for WebApplicationFactory<T> in integration tests ──

/// <summary>
/// Marker class that allows integration tests to reference the entry-point assembly.
/// Used by WebApplicationFactory&lt;Program&gt;.
/// </summary>
public partial class Program { }
