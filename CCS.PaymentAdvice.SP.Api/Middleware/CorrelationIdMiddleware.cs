using Serilog.Context;

namespace CCS.PaymentAdvice.SP.Api.Middleware;

/// <summary>
/// Propagates X-Correlation-Id across request/response and into Serilog LogContext.
/// If the inbound request has no X-Correlation-Id header, a new GUID is generated.
/// The CorrelationId is always returned in the response header.
/// </summary>
public class CorrelationIdMiddleware
{
    private const string HeaderName = "X-Correlation-Id";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault()
            ?? Guid.NewGuid().ToString();

        // Set on response before executing pipeline (so it's available even on errors)
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // Store in HttpContext.Items for downstream access (e.g., trace logger)
        context.Items["CorrelationId"] = correlationId;

        // Push into Serilog LogContext so all logs in this request scope include it
        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }
}
