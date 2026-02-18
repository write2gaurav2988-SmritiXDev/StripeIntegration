using System.Net;
using System.Text.Json;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Domain.Exceptions;

namespace StripeApp.Middleware;

/// <summary>
/// Global exception handler. Catches domain exceptions and maps to HTTP status codes.
/// Prevents stack traces from leaking to clients in non-development environments.
/// </summary>
public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var correlationId = context.Items["CorrelationId"]?.ToString() ?? "unknown";

        _logger.LogError(exception,
            "Unhandled exception | CorrelationId={CorrelationId} | Path={Path} | Message={Message}",
            correlationId, context.Request.Path, exception.Message);

        var (statusCode, code, message) = exception switch
        {
            EntityNotFoundException ex => (HttpStatusCode.NotFound, ex.Code, ex.Message),
            DuplicateEntityException ex => (HttpStatusCode.Conflict, ex.Code, ex.Message),
            AuthenticationException ex => (HttpStatusCode.Unauthorized, ex.Code, ex.Message),
            PaymentProcessingException ex => (HttpStatusCode.BadGateway, ex.Code, ex.Message),
            WebhookProcessingException ex => (HttpStatusCode.BadRequest, ex.Code, ex.Message),
            DomainException ex => (HttpStatusCode.BadRequest, ex.Code, ex.Message),
            UnauthorizedAccessException => (HttpStatusCode.Unauthorized, "UNAUTHORIZED", "Unauthorized"),
            _ => (HttpStatusCode.InternalServerError, "INTERNAL_ERROR",
                  _env.IsDevelopment() ? exception.Message : "An unexpected error occurred.")
        };

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";

        var response = new ApiErrorResponse(false, message, code);
        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
