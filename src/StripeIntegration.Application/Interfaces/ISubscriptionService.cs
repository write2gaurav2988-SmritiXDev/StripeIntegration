using StripeIntegration.Application.DTOs;

namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Application-level subscription service.
/// </summary>
public interface ISubscriptionService
{
    Task<SubscriptionCheckoutResponse> CreateSubscriptionCheckoutAsync(
        Guid userId,
        CreateSubscriptionCheckoutRequest request,
        CancellationToken ct = default);

    Task<SubscriptionDto?> GetSubscriptionAsync(Guid subscriptionId, CancellationToken ct = default);
    Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsByCustomerAsync(Guid customerId, CancellationToken ct = default);
    Task CancelSubscriptionAsync(Guid subscriptionId, CancellationToken ct = default);
}
