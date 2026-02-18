using System.Text.Json;
using Microsoft.Extensions.Logging;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Exceptions;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Application.Services;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly IUnitOfWork _uow;
    private readonly IStripeAdapter _stripe;
    private readonly IAuditService _audit;
    private readonly ILogger<SubscriptionService> _logger;

    public SubscriptionService(
        IUnitOfWork uow,
        IStripeAdapter stripe,
        IAuditService audit,
        ILogger<SubscriptionService> logger)
    {
        _uow = uow;
        _stripe = stripe;
        _audit = audit;
        _logger = logger;
    }

    public async Task<SubscriptionCheckoutResponse> CreateSubscriptionCheckoutAsync(
        Guid userId,
        CreateSubscriptionCheckoutRequest request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Creating subscription checkout for user {UserId}, price {PriceId}",
            userId, request.PriceId);

        var customer = await _uow.Customers.GetByUserIdAsync(userId, ct)
            ?? throw new EntityNotFoundException(nameof(Customer), userId);

        var baseUrl = "http://localhost:5051";
        int? trialDays = null;
        if (int.TryParse(request.TrialPeriodDays, out var parsed) && parsed > 0)
            trialDays = parsed;

        var (sessionId, url) = await _stripe.CreateSubscriptionCheckoutSessionAsync(
            customer.StripeCustomerId,
            request.PriceId,
            $"{baseUrl}/api/subscriptions/success?session_id={{CHECKOUT_SESSION_ID}}",
            $"{baseUrl}/api/subscriptions/cancel",
            trialDays,
            ct);

        _logger.LogInformation("Subscription checkout session {SessionId} created", sessionId);

        return new SubscriptionCheckoutResponse(sessionId, url);
    }

    public async Task<SubscriptionDto?> GetSubscriptionAsync(Guid subscriptionId, CancellationToken ct = default)
    {
        var sub = await _uow.Subscriptions.GetByIdAsync(subscriptionId, ct);
        return sub is null ? null : MapToDto(sub);
    }

    public async Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsByCustomerAsync(
        Guid customerId, CancellationToken ct = default)
    {
        var subs = await _uow.Subscriptions.GetByCustomerIdAsync(customerId, ct);
        return subs.Select(MapToDto).ToList();
    }

    public async Task CancelSubscriptionAsync(Guid subscriptionId, CancellationToken ct = default)
    {
        var sub = await _uow.Subscriptions.GetByIdAsync(subscriptionId, ct)
            ?? throw new EntityNotFoundException(nameof(Subscription), subscriptionId);

        await _stripe.CancelSubscriptionAsync(sub.StripeSubscriptionId, ct);

        sub.Status = SubscriptionStatus.Canceled;
        sub.CanceledAtUtc = DateTime.UtcNow;
        sub.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Subscriptions.UpdateAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(null, AuditAction.SubscriptionCanceled, nameof(Subscription),
            sub.Id.ToString(), JsonSerializer.Serialize(new { sub.StripeSubscriptionId }), ct: ct);

        _logger.LogInformation("Subscription {SubscriptionId} canceled", subscriptionId);
    }

    private static SubscriptionDto MapToDto(Subscription s) => new(
        s.Id, s.CustomerId, s.StripeSubscriptionId, s.StripePriceId,
        s.Status.ToString(), s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc,
        s.CancelAtPeriodEnd, s.CreatedAtUtc);
}
