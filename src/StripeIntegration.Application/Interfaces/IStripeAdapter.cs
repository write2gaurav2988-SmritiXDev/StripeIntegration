namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Adapter interface wrapping the Stripe SDK. Infrastructure implements this.
/// Controllers and services NEVER touch the Stripe SDK directly.
/// </summary>
public interface IStripeAdapter
{
    // ── Checkout ──
    Task<(string SessionId, string Url)> CreateOneTimeCheckoutSessionAsync(
        string stripeCustomerId,
        long amountInCents,
        string currency,
        string productName,
        string? description,
        Dictionary<string, string>? metadata,
        string successUrl,
        string cancelUrl,
        CancellationToken ct = default);

    Task<(string SessionId, string Url)> CreateSubscriptionCheckoutSessionAsync(
        string stripeCustomerId,
        string priceId,
        string successUrl,
        string cancelUrl,
        int? trialPeriodDays = null,
        CancellationToken ct = default);

    // ── Customer ──
    Task<string> CreateCustomerAsync(string email, string? name, CancellationToken ct = default);

    // ── Subscription management ──
    Task CancelSubscriptionAsync(string stripeSubscriptionId, CancellationToken ct = default);

    // ── Webhook ──
    (string EventId, string EventType, string ObjectJson) ConstructAndVerifyEvent(
        string payload, string signatureHeader, string webhookSecret);
}
