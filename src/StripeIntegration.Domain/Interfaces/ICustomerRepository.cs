using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface ICustomerRepository : IRepository<Customer>
{
    Task<Customer?> GetByStripeCustomerIdAsync(string stripeCustomerId, CancellationToken ct = default);
    Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
}
