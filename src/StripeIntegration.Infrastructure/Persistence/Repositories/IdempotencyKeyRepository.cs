using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Infrastructure.Persistence.Repositories;

public class IdempotencyKeyRepository : Repository<IdempotencyKey>, IIdempotencyKeyRepository
{
    public IdempotencyKeyRepository(AppDbContext context) : base(context) { }

    public async Task<IdempotencyKey?> GetByKeyAsync(string key, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(k => k.Key == key, ct);

    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
        => await _dbSet.AnyAsync(k => k.Key == key, ct);

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var expired = await _dbSet.Where(k => k.ExpiresAtUtc < DateTime.UtcNow).ToListAsync(ct);
        _dbSet.RemoveRange(expired);
    }
}
