namespace StripeApp.Middleware;

/// <summary>
/// Logs request/response summary including method, path, status code,
/// and elapsed time.
/// </summary>
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var startTime = DateTime.UtcNow;

        await _next(context);

        var elapsed = (DateTime.UtcNow - startTime).TotalMilliseconds;
        var correlationId = context.Items["CorrelationId"]?.ToString();

        _logger.LogInformation(
            "HTTP {Method} {Path} responded {StatusCode} in {Elapsed:F1}ms | CorrelationId={CorrelationId}",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            elapsed,
            correlationId);
    }
}
