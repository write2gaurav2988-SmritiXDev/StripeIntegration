using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Represents a recurring subscription lifecycle. Stripe identifiers stored
/// as plain strings to avoid coupling to Stripe SDK types.
/// </summary>
public class Subscription : BaseEntity
{
    public Guid CustomerId { get; set; }
    public string StripeSubscriptionId { get; set; } = string.Empty;
    public string StripePriceId { get; set; } = string.Empty;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Incomplete;
    public DateTime? CurrentPeriodStartUtc { get; set; }
    public DateTime? CurrentPeriodEndUtc { get; set; }
    public DateTime? CanceledAtUtc { get; set; }
    public bool CancelAtPeriodEnd { get; set; }

    // Navigation
    public Customer Customer { get; set; } = null!;
}
