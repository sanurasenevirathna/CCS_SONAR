using System.Net;
using System.Text.Json;
using CCS.PaymentAdvice.SP.Api.Data;
using CCS.PaymentAdvice.SP.Api.Data.Models;
using CCS.PaymentAdvice.SP.Api.Services;
using CCS.PaymentAdvice.SP.Api.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CCS.PaymentAdvice.SP.Api.Tests;

/// <summary>
/// Integration tests for Phase 2 gateway-readiness features:
///   - Health check endpoints (/ccs/health/live, /ccs/health/ready)
///   - Correlation ID middleware (X-Correlation-Id propagation)
///   - Forwarded headers middleware (does not break requests)
///   - HTTPS redirect behavior
/// Uses WebApplicationFactory with FakePaymentAdviceRepository to avoid SQL Server dependency.
/// </summary>
public class IntegrationTests : IClassFixture<IntegrationTests.CcsApiFactory>
{
    private readonly HttpClient _client;

    public IntegrationTests(CcsApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            // Do NOT follow redirects — we want to verify redirect behavior directly
            AllowAutoRedirect = false
        });
    }

    // ══════════════════════════════════════════════════════════════
    //  A) HEALTH CHECK TESTS
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task HealthLive_ReturnsOk()
    {
        var response = await _client.GetAsync("/ccs/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var status = doc.RootElement.GetProperty("status").GetString();
        Assert.Equal("Healthy", status);
    }

    [Fact]
    public async Task HealthReady_ReturnsValidResponse()
    {
        var response = await _client.GetAsync("/ccs/health/ready");

        // Should be 200 Healthy or 503 if trace folder is inaccessible.
        Assert.True(
            response.StatusCode == HttpStatusCode.OK ||
            response.StatusCode == HttpStatusCode.ServiceUnavailable,
            $"Expected 200 or 503 but got {(int)response.StatusCode}");

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty("status", out _), "Response should have 'status' property");
        Assert.True(doc.RootElement.TryGetProperty("checks", out _), "Response should have 'checks' array");
    }

    // ══════════════════════════════════════════════════════════════
    //  B) CORRELATION ID MIDDLEWARE TESTS
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task CorrelationId_WhenProvided_IsEchoedInResponse()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/ccs/health/live");
        var expectedId = "test-corr-id-12345";
        request.Headers.Add("X-Correlation-Id", expectedId);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-Id"), "Response should contain X-Correlation-Id header");

        var actual = response.Headers.GetValues("X-Correlation-Id").First();
        Assert.Equal(expectedId, actual);
    }

    [Fact]
    public async Task CorrelationId_WhenNotProvided_IsGeneratedInResponse()
    {
        var response = await _client.GetAsync("/ccs/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-Id"), "Response should contain X-Correlation-Id header");

        var correlationId = response.Headers.GetValues("X-Correlation-Id").First();
        Assert.False(string.IsNullOrWhiteSpace(correlationId), "Generated correlation ID should not be empty");

        // Should be a valid GUID format
        Assert.True(Guid.TryParse(correlationId, out _), $"Generated correlation ID '{correlationId}' should be a valid GUID");
    }

    // ══════════════════════════════════════════════════════════════
    //  C) FORWARDED HEADERS TESTS
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task ForwardedHeaders_DoNotBreakRequests()
    {
        // Simulate a request with X-Forwarded-For and X-Forwarded-Proto headers
        var request = new HttpRequestMessage(HttpMethod.Get, "/ccs/health/live");
        request.Headers.Add("X-Forwarded-For", "203.0.113.50");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await _client.SendAsync(request);

        // The request should succeed — forwarded headers should not cause errors
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ══════════════════════════════════════════════════════════════
    //  D) HTTPS REDIRECTION TESTS
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task HttpsRedirection_InTestEnvironment_DoesNotRedirect()
    {
        // The test factory sets environment to "Testing" (not Development),
        // so HTTPS redirection should NOT be active.
        var response = await _client.GetAsync("/ccs/health/live");

        // Should get 200 OK, NOT a 301/307 redirect
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ══════════════════════════════════════════════════════════════
    //  E) EXISTING API ENDPOINTS STILL WORK
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExistingEndpoints_GetByTxnRef_Returns404ForMissing()
    {
        AuthenticateClient();
        // Verify that existing endpoints are not broken by new middleware
        var response = await _client.GetAsync("/ccs/api/v1/payment-advices/REF-DOES-NOT-EXIST");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Should return valid ErrorResponse JSON
        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("NOT_FOUND", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ExistingEndpoints_PostValidation_Returns400ForBadInstitution()
    {
        // Test that POST endpoint still works with validation
        var json = """
        {
            "institution_id": "BANK-01",
            "policy_number": "POL-88899900",
            "amount": 5000.00,
            "currency": "LKR",
            "txn_ref": "REF-INTEG-001",
            "txn_date": "2023-10-27T10:00:00Z"
        }
        """;

        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        AuthenticateClient("BANK-01"); // Token binds to request institution
        var response = await _client.PostAsync("/ccs/api/v1/payment-advices", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("REJECTED", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CreatePaymentAdvice_WithMismatchedInstitution_ReturnsForbidden()
    {
        var json = """
        {
            "institution_id": "INT-002",
            "policy_number": "POL-88899900",
            "amount": 5000.00,
            "currency": "LKR",
            "txn_ref": "REF-INTEG-SPOOF",
            "txn_date": "2023-10-27T10:00:00Z"
        }
        """;
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        
        AuthenticateClient("INT-001"); // Token has INT-001 claim!
        var response = await _client.PostAsync("/ccs/api/v1/payment-advices", content);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("FORBIDDEN", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task GetPaymentAdvice_WithMismatchedInstitution_ReturnsNotFound()
    {
        // First, create a valid record using INT-002's token
        AuthenticateClient("INT-002");
        var createJson = """
        {
            "institution_id": "INT-002",
            "policy_number": "POL-88899900",
            "amount": 5000.00,
            "currency": "LKR",
            "txn_ref": "REF-SECRET-002",
            "txn_date": "2023-10-27T10:00:00Z"
        }
        """;
        var content = new StringContent(createJson, System.Text.Encoding.UTF8, "application/json");
        var createResponse = await _client.PostAsync("/ccs/api/v1/payment-advices", content);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        // Now, log back in as INT-001 and attempt to read INT-002's record
        AuthenticateClient("INT-001");
        var getResponse = await _client.GetAsync("/ccs/api/v1/payment-advices/REF-SECRET-002");

        // The exact requirement says to return NOT_FOUND (or FORBIDDEN)
        // Our service returns 404 NOT_FOUND for anti-enumeration
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
        
        var getBody = await getResponse.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(getBody);
        Assert.Equal("NOT_FOUND", doc.RootElement.GetProperty("status").GetString());
    }
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task TokenEndpoint_EmptyPayload_Returns400()
    {
        var json = "{}";
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/ccs/api/v1/auth/token", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("REJECTED", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task TokenEndpoint_WrongApiKey_Returns401()
    {
        var json = """
        {
            "institution_id": "INT-001",
            "api_key": "completely-wrong-key"
        }
        """;
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/ccs/api/v1/auth/token", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("UNAUTHORIZED", doc.RootElement.GetProperty("status").GetString());
        Assert.True(doc.RootElement.TryGetProperty("timestamp", out _), "Error response should have 'timestamp' property");
    }

    [Fact]
    public async Task TokenEndpoint_WrongInstitutionId_Returns401()
    {
        var json = """
        {
            "institution_id": "NONEXISTENT-BANK",
            "api_key": "any-key"
        }
        """;
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/ccs/api/v1/auth/token", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("UNAUTHORIZED", doc.RootElement.GetProperty("status").GetString());
        Assert.True(doc.RootElement.TryGetProperty("timestamp", out _), "Error response should have 'timestamp' property");
    }

    // ══════════════════════════════════════════════════════════════
    //  G) SWAGGER SECURITY SCHEME TEST
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task SwaggerJson_ContainsBearerSecurityScheme()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);

        // Verify securityDefinitions / components.securitySchemes contains "Bearer"
        var components = doc.RootElement.GetProperty("components");
        var securitySchemes = components.GetProperty("securitySchemes");
        Assert.True(securitySchemes.TryGetProperty("Bearer", out var bearerScheme),
            "Swagger JSON should contain a 'Bearer' security scheme");
        Assert.Equal("http", bearerScheme.GetProperty("type").GetString());
        Assert.Equal("bearer", bearerScheme.GetProperty("scheme").GetString());
    }

    // ══════════════════════════════════════════════════════════════
    //  H) NEW POLICY VALIDATION ENDPOINT TESTS
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task ValidatePolicy_ValidAndActive_ReturnsIsValidTrue()
    {
        AuthenticateClient();
        var response = await _client.GetAsync("/ccs/api/v1/policies/POL-88899900/validate");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("POL-88899900", doc.RootElement.GetProperty("policyNumber").GetString());
        Assert.True(doc.RootElement.GetProperty("isValid").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task ValidatePolicy_Inactive_ReturnsIsValidTrueButIsActiveFalse()
    {
        AuthenticateClient();
        var response = await _client.GetAsync("/ccs/api/v1/policies/POL-11122233/validate");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("POL-11122233", doc.RootElement.GetProperty("policyNumber").GetString());
        Assert.True(doc.RootElement.GetProperty("isValid").GetBoolean());
        Assert.False(doc.RootElement.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task ValidatePolicy_DoesNotExist_ReturnsIsValidFalse()
    {
        AuthenticateClient();
        var response = await _client.GetAsync("/ccs/api/v1/policies/POL-UNKNOWN/validate");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("POL-UNKNOWN", doc.RootElement.GetProperty("policyNumber").GetString());
        Assert.False(doc.RootElement.GetProperty("isValid").GetBoolean());
        Assert.False(doc.RootElement.GetProperty("isActive").GetBoolean());
    }

    // ══════════════════════════════════════════════════════════════
    //  TEST FACTORY & HELPERS
    // ══════════════════════════════════════════════════════════════

    private void AuthenticateClient(string institutionId = "INT-001")
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes("SuperSecretKeyThatMustBeAtLeast256BitsLongForHMACSHA256SignatureGeneration123!@@#"));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new System.Security.Claims.Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, institutionId),
            new System.Security.Claims.Claim("institution_id", institutionId),
            new System.Security.Claims.Claim("name", "Test Bank"),
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Admin")
        };

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: "CCS.PaymentAdvice.Api",
            audience: "CCS.PaymentAdvice.Clients",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(60),
            signingCredentials: creds
        );

        var tokenString = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenString);
    }

    /// <summary>
    /// Custom WebApplicationFactory that replaces IPaymentAdviceRepository
    /// and SMS sender with a fake, suitable for integration testing.
    /// </summary>
    public class CcsApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureServices(services =>
            {
                // ── Replace DB Repository with Fake ──
                services.RemoveAll(typeof(IPaymentAdviceRepository));
                var fakeRepo = new FakePaymentAdviceRepository(
                    new List<InstitutionRecord> 
                    {
                        new InstitutionRecord { InstitutionId = "INT-001", Name = "Test Bank 1", IsActive = true },
                        new InstitutionRecord { InstitutionId = "INT-002", Name = "Test Bank 2", IsActive = true }
                    },
                    new List<PolicyRecord>
                    {
                        new PolicyRecord { PolicyNumber = "POL-88899900", IsActive = true, ContactNumber = "+123456789" },
                        new PolicyRecord { PolicyNumber = "POL-11122233", IsActive = false }
                    }
                );
                services.AddSingleton<IPaymentAdviceRepository>(fakeRepo);

                // ── Replace Auth Repository with Fake ──
                services.RemoveAll(typeof(IAuthRepository));
                var fakeAuthRepo = new FakeAuthRepository();
                // Seed a valid institution for test cases that use INT-001
                fakeAuthRepo.SeedInstitution("INT-001", "Test Bank", "1bfa3ec2ddaa222d484439c36ecdd18ecadbec00d8cc80155b410a5eb57f70b2"); // Hash for "correct-api-key" or we can just let tests fail if they don't provide correct key, but our existing tests don't actually hit the auth token endpoint with correct credentials except maybe if we add one.
                // Actually the integration tests AuthEndpoint_WrongApiKey and AuthEndpoint_WrongInstitutionId use INT-001 with 'completely-wrong-key', so the test will correctly return 401. Let me just seed it with a dummy hash.
                fakeAuthRepo.SeedInstitution("INT-001", "Test Bank", "dummy-hash");
                services.AddSingleton<IAuthRepository>(fakeAuthRepo);

                // ── Remove the SQL Server health check (if any) ──
                services.RemoveAll(typeof(Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck));

                // ── Replace SMS sender with fake ──
                services.RemoveAll(typeof(ISmsSender));
                services.AddSingleton<ISmsSender, FakeSmsSender>();

                // ── Override trace log folder to temp directory ──
                services.Configure<CCS.PaymentAdvice.SP.Api.Logging.TraceLogSettings>(settings =>
                {
                    settings.BaseFolder = Path.Combine(Path.GetTempPath(), "ccs-sp-test-trace-" + Guid.NewGuid().ToString("N")[..8]);
                    settings.EnablePerTransactionFiles = true;
                });
            });
        }
    }
}
