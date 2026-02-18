using StripeIntegration.Domain.Interfaces;
using StripeIntegration.Infrastructure.Persistence.Repositories;

namespace StripeIntegration.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public IUserRepository Users { get; }
    public ICustomerRepository Customers { get; }
    public IPaymentRepository Payments { get; }
    public ISubscriptionRepository Subscriptions { get; }
    public IWebhookEventRepository WebhookEvents { get; }
    public IAuditLogRepository AuditLogs { get; }
    public IIdempotencyKeyRepository IdempotencyKeys { get; }

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
        Users = new UserRepository(context);
        Customers = new CustomerRepository(context);
        Payments = new PaymentRepository(context);
        Subscriptions = new SubscriptionRepository(context);
        WebhookEvents = new WebhookEventRepository(context);
        AuditLogs = new AuditLogRepository(context);
        IdempotencyKeys = new IdempotencyKeyRepository(context);
    }

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await _context.SaveChangesAsync(ct);

    public void Dispose() => _context.Dispose();
}
