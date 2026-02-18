namespace StripeIntegration.Domain.Interfaces;

/// <summary>
/// Unit of work coordinates transactions across multiple repositories.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    IUserRepository Users { get; }
    ICustomerRepository Customers { get; }
    IPaymentRepository Payments { get; }
    ISubscriptionRepository Subscriptions { get; }
    IWebhookEventRepository WebhookEvents { get; }
    IAuditLogRepository AuditLogs { get; }
    IIdempotencyKeyRepository IdempotencyKeys { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
