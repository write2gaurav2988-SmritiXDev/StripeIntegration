using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Infrastructure.Persistence.Repositories;

public class PaymentRepository : Repository<Payment>, IPaymentRepository
{
    public PaymentRepository(AppDbContext context) : base(context) { }

    public async Task<Payment?> GetByStripeSessionIdAsync(string sessionId, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(p => p.StripeSessionId == sessionId, ct);

    public async Task<Payment?> GetByPaymentIntentIdAsync(string paymentIntentId, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(p => p.StripePaymentIntentId == paymentIntentId, ct);

    public async Task<IReadOnlyList<Payment>> GetByCustomerIdAsync(Guid customerId, CancellationToken ct = default)
        => await _dbSet.Where(p => p.CustomerId == customerId).AsNoTracking().ToListAsync(ct);
}
