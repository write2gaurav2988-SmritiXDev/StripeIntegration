using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface IWebhookEventRepository : IRepository<WebhookEvent>
{
    Task<WebhookEvent?> GetByStripeEventIdAsync(string stripeEventId, CancellationToken ct = default);
    Task<bool> ExistsAsync(string stripeEventId, CancellationToken ct = default);
}
