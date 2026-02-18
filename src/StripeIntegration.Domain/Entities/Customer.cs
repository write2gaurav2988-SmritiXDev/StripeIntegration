namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Maps an application user to a Stripe Customer object.
/// Decoupled from Stripe SDK types — stores only the external identifier.
/// </summary>
public class Customer : BaseEntity
{
    public Guid UserId { get; set; }
    public string StripeCustomerId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string Currency { get; set; } = "cad";

    // Navigation
    public User User { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}
