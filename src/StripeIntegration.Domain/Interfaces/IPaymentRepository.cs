using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface IPaymentRepository : IRepository<Payment>
{
    Task<Payment?> GetByStripeSessionIdAsync(string sessionId, CancellationToken ct = default);
    Task<Payment?> GetByPaymentIntentIdAsync(string paymentIntentId, CancellationToken ct = default);
    Task<IReadOnlyList<Payment>> GetByCustomerIdAsync(Guid customerId, CancellationToken ct = default);
}
