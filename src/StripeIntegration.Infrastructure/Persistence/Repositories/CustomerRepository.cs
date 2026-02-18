using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Infrastructure.Persistence.Repositories;

public class CustomerRepository : Repository<Customer>, ICustomerRepository
{
    public CustomerRepository(AppDbContext context) : base(context) { }

    public async Task<Customer?> GetByStripeCustomerIdAsync(string stripeCustomerId, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(c => c.StripeCustomerId == stripeCustomerId, ct);

    public async Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(c => c.UserId == userId, ct);
}
