using StripeIntegration.Application.DTOs;

namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Application-level payment service. Orchestrates domain + Stripe adapter.
/// </summary>
public interface IPaymentService
{
    Task<CheckoutSessionResponse> CreateCheckoutSessionAsync(
        Guid userId,
        CreateCheckoutSessionRequest request,
        CancellationToken ct = default);

    Task<PaymentDto?> GetPaymentAsync(Guid paymentId, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentDto>> GetPaymentsByCustomerAsync(Guid customerId, CancellationToken ct = default);
}
