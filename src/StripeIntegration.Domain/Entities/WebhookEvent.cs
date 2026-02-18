using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Records every inbound Stripe webhook event for idempotent processing,
/// replay, and audit purposes.
/// </summary>
public class WebhookEvent : BaseEntity
{
    public string StripeEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public WebhookEventStatus Status { get; set; } = WebhookEventStatus.Received;
    public string? PayloadJson { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public int RetryCount { get; set; }
}
