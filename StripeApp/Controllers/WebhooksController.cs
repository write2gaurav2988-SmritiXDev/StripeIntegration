using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;

namespace StripeApp.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WebhooksController : ControllerBase
{
    private readonly IWebhookService _webhookService;
    private readonly ILogger<WebhooksController> _logger;

    public WebhooksController(IWebhookService webhookService, ILogger<WebhooksController> logger)
    {
        _webhookService = webhookService;
        _logger = logger;
    }

    /// <summary>
    /// Stripe sends webhook events here. This endpoint is NOT behind auth —
    /// security is enforced via Stripe signature verification inside the service.
    /// </summary>
    [HttpPost("stripe")]
    [AllowAnonymous]
    public async Task<IActionResult> HandleStripeWebhook(CancellationToken ct)
    {
        // Read raw body (needed for Stripe signature verification)
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers["Stripe-Signature"].FirstOrDefault();
        if (string.IsNullOrEmpty(signature))
        {
            _logger.LogWarning("Webhook received without Stripe-Signature header");
            return BadRequest(new ApiErrorResponse(false, "Missing Stripe-Signature header"));
        }

        var result = await _webhookService.ProcessWebhookAsync(payload, signature, ct);

        if (result.Success)
            return Ok(new { received = true, message = result.Message });

        // Return 200 even for processing errors to prevent Stripe retries on app-level bugs
        // Log failures for manual investigation
        _logger.LogError("Webhook processing failed: {Message}", result.Message);
        return Ok(new { received = true, message = result.Message });
    }
}
