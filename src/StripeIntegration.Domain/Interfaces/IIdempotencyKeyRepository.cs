using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface IIdempotencyKeyRepository : IRepository<IdempotencyKey>
{
    Task<IdempotencyKey?> GetByKeyAsync(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}
