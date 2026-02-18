using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Application.Services;

/// <summary>
/// Orchestrates webhook processing with:
///  1. Signature verification (via IStripeAdapter)
///  2. Idempotency check
///  3. Event routing to domain handlers
///  4. Audit logging
/// </summary>
public sealed class WebhookService : IWebhookService
{
    private readonly IUnitOfWork _uow;
    private readonly IStripeAdapter _stripe;
    private readonly IAuditService _audit;
    private readonly IConfiguration _config;
    private readonly ILogger<WebhookService> _logger;

    public WebhookService(
        IUnitOfWork uow,
        IStripeAdapter stripe,
        IAuditService audit,
        IConfiguration config,
        ILogger<WebhookService> logger)
    {
        _uow = uow;
        _stripe = stripe;
        _audit = audit;
        _config = config;
        _logger = logger;
    }

    public async Task<WebhookResult> ProcessWebhookAsync(
        string payload, string signatureHeader, CancellationToken ct = default)
    {
        // 1. Verify signature — throws if invalid
        var webhookSecret = _config["Stripe:WebhookSecret"]
            ?? throw new InvalidOperationException("Stripe:WebhookSecret not configured");

        string eventId, eventType, objectJson;
        try
        {
            (eventId, eventType, objectJson) = _stripe.ConstructAndVerifyEvent(payload, signatureHeader, webhookSecret);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Webhook signature verification failed");
            return new WebhookResult(false, "Signature verification failed");
        }

        _logger.LogInformation("Webhook received: {EventType} ({EventId})", eventType, eventId);

        // 2. Idempotency check
        if (await _uow.WebhookEvents.ExistsAsync(eventId, ct))
        {
            _logger.LogInformation("Duplicate webhook event {EventId}, skipping", eventId);
            return new WebhookResult(true, "Already processed");
        }

        // 3. Persist event record
        var webhookEvent = new WebhookEvent
        {
            StripeEventId = eventId,
            EventType = eventType,
            Status = WebhookEventStatus.Processing,
            PayloadJson = payload
        };
        await _uow.WebhookEvents.AddAsync(webhookEvent, ct);
        await _uow.SaveChangesAsync(ct);

        // 4. Route to handler
        try
        {
            await RouteEventAsync(eventType, objectJson, ct);

            webhookEvent.Status = WebhookEventStatus.Processed;
            webhookEvent.ProcessedAtUtc = DateTime.UtcNow;
            await _uow.WebhookEvents.UpdateAsync(webhookEvent, ct);
            await _uow.SaveChangesAsync(ct);

            await _audit.LogAsync(null, AuditAction.WebhookProcessed, nameof(WebhookEvent),
                eventId, JsonSerializer.Serialize(new { eventType }), ct: ct);

            return new WebhookResult(true, "Processed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing webhook {EventId} ({EventType})", eventId, eventType);

            webhookEvent.Status = WebhookEventStatus.Failed;
            webhookEvent.ErrorMessage = ex.Message;
            webhookEvent.RetryCount++;
            await _uow.WebhookEvents.UpdateAsync(webhookEvent, ct);
            await _uow.SaveChangesAsync(ct);

            await _audit.LogAsync(null, AuditAction.WebhookFailed, nameof(WebhookEvent),
                eventId, JsonSerializer.Serialize(new { eventType, error = ex.Message }), ct: ct);

            return new WebhookResult(false, ex.Message);
        }
    }

    private async Task RouteEventAsync(string eventType, string objectJson, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(objectJson);
        var root = doc.RootElement;

        switch (eventType)
        {
            case "checkout.session.completed":
                await HandleCheckoutCompletedAsync(root, ct);
                break;

            case "invoice.paid":
                await HandleInvoicePaidAsync(root, ct);
                break;

            case "invoice.payment_failed":
                await HandleInvoicePaymentFailedAsync(root, ct);
                break;

            case "customer.subscription.updated":
                await HandleSubscriptionUpdatedAsync(root, ct);
                break;

            case "customer.subscription.deleted":
                await HandleSubscriptionDeletedAsync(root, ct);
                break;

            case "payment_intent.succeeded":
                await HandlePaymentIntentSucceededAsync(root, ct);
                break;

            case "payment_intent.payment_failed":
                await HandlePaymentIntentFailedAsync(root, ct);
                break;

            default:
                _logger.LogInformation("Unhandled event type: {EventType}", eventType);
                break;
        }
    }

    private async Task HandleCheckoutCompletedAsync(JsonElement data, CancellationToken ct)
    {
        var sessionId = data.GetProperty("id").GetString()!;
        var mode = data.GetProperty("mode").GetString();

        if (mode == "payment")
        {
            var payment = await _uow.Payments.GetByStripeSessionIdAsync(sessionId, ct);
            if (payment is not null)
            {
                payment.Status = PaymentStatus.Succeeded;
                payment.PaidAtUtc = DateTime.UtcNow;
                if (data.TryGetProperty("payment_intent", out var piProp))
                    payment.StripePaymentIntentId = piProp.GetString();
                payment.UpdatedAtUtc = DateTime.UtcNow;
                await _uow.Payments.UpdateAsync(payment, ct);
            }
        }
        else if (mode == "subscription")
        {
            var stripeSubId = data.TryGetProperty("subscription", out var subProp) ? subProp.GetString() : null;
            var customerStripeId = data.TryGetProperty("customer", out var custProp) ? custProp.GetString() : null;

            if (stripeSubId is not null && customerStripeId is not null)
            {
                var customer = await _uow.Customers.GetByStripeCustomerIdAsync(customerStripeId, ct);
                if (customer is not null)
                {
                    var subscription = new Subscription
                    {
                        CustomerId = customer.Id,
                        StripeSubscriptionId = stripeSubId,
                        StripePriceId = "pending", // Updated on subscription.updated event
                        Status = SubscriptionStatus.Active
                    };
                    await _uow.Subscriptions.AddAsync(subscription, ct);

                    await _audit.LogAsync(customer.UserId, AuditAction.SubscriptionCreated,
                        nameof(Subscription), subscription.Id.ToString(), ct: ct);
                }
            }
        }
    }

    private async Task HandleInvoicePaidAsync(JsonElement data, CancellationToken ct)
    {
        var subId = data.TryGetProperty("subscription", out var subProp) ? subProp.GetString() : null;
        if (subId is null) return;

        var sub = await _uow.Subscriptions.GetByStripeSubscriptionIdAsync(subId, ct);
        if (sub is null) return;

        sub.Status = SubscriptionStatus.Active;
        sub.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Subscriptions.UpdateAsync(sub, ct);

        await _audit.LogAsync(null, AuditAction.SubscriptionRenewed, nameof(Subscription), sub.Id.ToString(), ct: ct);
    }

    private async Task HandleInvoicePaymentFailedAsync(JsonElement data, CancellationToken ct)
    {
        var subId = data.TryGetProperty("subscription", out var subProp) ? subProp.GetString() : null;
        if (subId is null) return;

        var sub = await _uow.Subscriptions.GetByStripeSubscriptionIdAsync(subId, ct);
        if (sub is null) return;

        sub.Status = SubscriptionStatus.PastDue;
        sub.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Subscriptions.UpdateAsync(sub, ct);
    }

    private async Task HandleSubscriptionUpdatedAsync(JsonElement data, CancellationToken ct)
    {
        var stripeSubId = data.GetProperty("id").GetString()!;
        var sub = await _uow.Subscriptions.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        if (sub is null) return;

        var status = data.GetProperty("status").GetString();
        sub.Status = MapSubscriptionStatus(status);
        sub.CancelAtPeriodEnd = data.TryGetProperty("cancel_at_period_end", out var capeProp) && capeProp.GetBoolean();

        if (data.TryGetProperty("current_period_start", out var cps))
            sub.CurrentPeriodStartUtc = DateTimeOffset.FromUnixTimeSeconds(cps.GetInt64()).UtcDateTime;
        if (data.TryGetProperty("current_period_end", out var cpe))
            sub.CurrentPeriodEndUtc = DateTimeOffset.FromUnixTimeSeconds(cpe.GetInt64()).UtcDateTime;

        // Update price if present in items
        if (data.TryGetProperty("items", out var items) &&
            items.TryGetProperty("data", out var itemsData) &&
            itemsData.GetArrayLength() > 0)
        {
            var firstItem = itemsData[0];
            if (firstItem.TryGetProperty("price", out var price) &&
                price.TryGetProperty("id", out var priceId))
            {
                sub.StripePriceId = priceId.GetString() ?? sub.StripePriceId;
            }
        }

        sub.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Subscriptions.UpdateAsync(sub, ct);

        await _audit.LogAsync(null, AuditAction.SubscriptionUpdated, nameof(Subscription),
            sub.Id.ToString(), JsonSerializer.Serialize(new { status, sub.CancelAtPeriodEnd }), ct: ct);
    }

    private async Task HandleSubscriptionDeletedAsync(JsonElement data, CancellationToken ct)
    {
        var stripeSubId = data.GetProperty("id").GetString()!;
        var sub = await _uow.Subscriptions.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        if (sub is null) return;

        sub.Status = SubscriptionStatus.Canceled;
        sub.CanceledAtUtc = DateTime.UtcNow;
        sub.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Subscriptions.UpdateAsync(sub, ct);

        await _audit.LogAsync(null, AuditAction.SubscriptionCanceled, nameof(Subscription), sub.Id.ToString(), ct: ct);
    }

    private async Task HandlePaymentIntentSucceededAsync(JsonElement data, CancellationToken ct)
    {
        var piId = data.GetProperty("id").GetString()!;
        var payment = await _uow.Payments.GetByPaymentIntentIdAsync(piId, ct);
        if (payment is null) return;

        payment.Status = PaymentStatus.Succeeded;
        payment.PaidAtUtc = DateTime.UtcNow;
        payment.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Payments.UpdateAsync(payment, ct);

        await _audit.LogAsync(null, AuditAction.PaymentSucceeded, nameof(Payment), payment.Id.ToString(), ct: ct);
    }

    private async Task HandlePaymentIntentFailedAsync(JsonElement data, CancellationToken ct)
    {
        var piId = data.GetProperty("id").GetString()!;
        var payment = await _uow.Payments.GetByPaymentIntentIdAsync(piId, ct);
        if (payment is null) return;

        payment.Status = PaymentStatus.Failed;
        payment.UpdatedAtUtc = DateTime.UtcNow;
        await _uow.Payments.UpdateAsync(payment, ct);

        await _audit.LogAsync(null, AuditAction.PaymentFailed, nameof(Payment), payment.Id.ToString(), ct: ct);
    }

    private static SubscriptionStatus MapSubscriptionStatus(string? status) => status switch
    {
        "active" => SubscriptionStatus.Active,
        "past_due" => SubscriptionStatus.PastDue,
        "canceled" => SubscriptionStatus.Canceled,
        "unpaid" => SubscriptionStatus.Unpaid,
        "trialing" => SubscriptionStatus.Trialing,
        "incomplete" => SubscriptionStatus.Incomplete,
        "incomplete_expired" => SubscriptionStatus.IncompleteExpired,
        "paused" => SubscriptionStatus.Paused,
        _ => SubscriptionStatus.Incomplete
    };
}
