using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Represents a one-time payment lifecycle. Stripe-agnostic — stores
/// identifiers only, not Stripe SDK objects.
/// </summary>
public class Payment : BaseEntity
{
    public Guid CustomerId { get; set; }
    public string StripeSessionId { get; set; } = string.Empty;
    public string? StripePaymentIntentId { get; set; }
    public long AmountInCents { get; set; }
    public string Currency { get; set; } = "cad";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? Description { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime? PaidAtUtc { get; set; }

    // Navigation
    public Customer Customer { get; set; } = null!;
}
