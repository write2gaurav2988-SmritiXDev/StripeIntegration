using StripeIntegration.Application.DTOs;

namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Processes inbound Stripe webhooks with idempotency and signature verification.
/// </summary>
public interface IWebhookService
{
    Task<WebhookResult> ProcessWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default);
}
