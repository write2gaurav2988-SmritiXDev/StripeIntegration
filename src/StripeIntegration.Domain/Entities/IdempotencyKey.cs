namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Ensures webhook events are processed exactly once.
/// Keyed by the Stripe event ID + event type.
/// </summary>
public class IdempotencyKey : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public string? ResponseJson { get; set; }
}
