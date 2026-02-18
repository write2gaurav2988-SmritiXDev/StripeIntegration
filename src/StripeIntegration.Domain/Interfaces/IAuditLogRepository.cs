using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface IAuditLogRepository : IRepository<AuditLog>
{
    Task<IReadOnlyList<AuditLog>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLog>> GetByCorrelationIdAsync(string correlationId, CancellationToken ct = default);
}
