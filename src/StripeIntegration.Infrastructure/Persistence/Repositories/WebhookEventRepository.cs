using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Infrastructure.Persistence.Repositories;

public class WebhookEventRepository : Repository<WebhookEvent>, IWebhookEventRepository
{
    public WebhookEventRepository(AppDbContext context) : base(context) { }

    public async Task<WebhookEvent?> GetByStripeEventIdAsync(string stripeEventId, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(w => w.StripeEventId == stripeEventId, ct);

    public async Task<bool> ExistsAsync(string stripeEventId, CancellationToken ct = default)
        => await _dbSet.AnyAsync(w => w.StripeEventId == stripeEventId, ct);
}
