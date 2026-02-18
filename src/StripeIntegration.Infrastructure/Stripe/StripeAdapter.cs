using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Stripe;
using Stripe.Checkout;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Exceptions;

namespace StripeIntegration.Infrastructure.Stripe;

/// <summary>
/// Concrete Stripe SDK adapter. This is the ONLY class that references Stripe types.
/// All other code interacts with IStripeAdapter.
/// </summary>
public sealed class StripeAdapter : IStripeAdapter
{
    private readonly ILogger<StripeAdapter> _logger;

    public StripeAdapter(IConfiguration config, ILogger<StripeAdapter> logger)
    {
        _logger = logger;

        var apiKey = config["Stripe:SecretKey"]
            ?? throw new InvalidOperationException("Stripe:SecretKey is not configured.");

        StripeConfiguration.ApiKey = apiKey;
    }

    public async Task<(string SessionId, string Url)> CreateOneTimeCheckoutSessionAsync(
        string stripeCustomerId,
        long amountInCents,
        string currency,
        string productName,
        string? description,
        Dictionary<string, string>? metadata,
        string successUrl,
        string cancelUrl,
        CancellationToken ct = default)
    {
        _logger.LogDebug("Creating one-time checkout for customer {CustomerId}", stripeCustomerId);

        var options = new SessionCreateOptions
        {
            Customer = stripeCustomerId,
            PaymentMethodTypes = new List<string> { "card" },
            Mode = "payment",
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            LineItems = new List<SessionLineItemOptions>
            {
                new()
                {
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = currency,
                        UnitAmount = amountInCents,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = productName,
                            Description = description
                        }
                    },
                    Quantity = 1
                }
            },
            Metadata = metadata ?? new Dictionary<string, string>()
        };

        try
        {
            var service = new SessionService();
            var session = await service.CreateAsync(options, cancellationToken: ct);

            _logger.LogInformation("Checkout session {SessionId} created", session.Id);
            return (session.Id, session.Url);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe error creating checkout session");
            throw new PaymentProcessingException($"Stripe checkout error: {ex.Message}", ex);
        }
    }

    public async Task<(string SessionId, string Url)> CreateSubscriptionCheckoutSessionAsync(
        string stripeCustomerId,
        string priceId,
        string successUrl,
        string cancelUrl,
        int? trialPeriodDays = null,
        CancellationToken ct = default)
    {
        _logger.LogDebug("Creating subscription checkout for customer {CustomerId}, price {PriceId}",
            stripeCustomerId, priceId);

        var options = new SessionCreateOptions
        {
            Customer = stripeCustomerId,
            PaymentMethodTypes = new List<string> { "card" },
            Mode = "subscription",
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            LineItems = new List<SessionLineItemOptions>
            {
                new()
                {
                    Price = priceId,
                    Quantity = 1
                }
            }
        };

        if (trialPeriodDays.HasValue)
        {
            options.SubscriptionData = new SessionSubscriptionDataOptions
            {
                TrialPeriodDays = trialPeriodDays.Value
            };
        }

        try
        {
            var service = new SessionService();
            var session = await service.CreateAsync(options, cancellationToken: ct);

            _logger.LogInformation("Subscription checkout session {SessionId} created", session.Id);
            return (session.Id, session.Url);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe error creating subscription checkout");
            throw new PaymentProcessingException($"Stripe subscription checkout error: {ex.Message}", ex);
        }
    }

    public async Task<string> CreateCustomerAsync(string email, string? name, CancellationToken ct = default)
    {
        _logger.LogDebug("Creating Stripe customer for {Email}", email);

        var options = new CustomerCreateOptions
        {
            Email = email,
            Name = name,
            Metadata = new Dictionary<string, string>
            {
                ["source"] = "stripe_integration_demo",
                ["environment"] = "test"
            }
        };

        try
        {
            var service = new CustomerService();
            var customer = await service.CreateAsync(options, cancellationToken: ct);

            _logger.LogInformation("Stripe customer {CustomerId} created for {Email}", customer.Id, email);
            return customer.Id;
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe error creating customer");
            throw new PaymentProcessingException($"Stripe customer creation error: {ex.Message}", ex);
        }
    }

    public async Task CancelSubscriptionAsync(string stripeSubscriptionId, CancellationToken ct = default)
    {
        _logger.LogDebug("Canceling subscription {SubscriptionId}", stripeSubscriptionId);

        try
        {
            var service = new SubscriptionService();
            await service.CancelAsync(stripeSubscriptionId, cancellationToken: ct);

            _logger.LogInformation("Subscription {SubscriptionId} canceled in Stripe", stripeSubscriptionId);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe error canceling subscription");
            throw new PaymentProcessingException($"Stripe subscription cancellation error: {ex.Message}", ex);
        }
    }

    public (string EventId, string EventType, string ObjectJson) ConstructAndVerifyEvent(
        string payload, string signatureHeader, string webhookSecret)
    {
        try
        {
            var stripeEvent = EventUtility.ConstructEvent(payload, signatureHeader, webhookSecret);

            // Serialize the event data object back to JSON for domain-layer consumption
            var objectJson = stripeEvent.Data.RawObject?.ToString() ?? "{}";

            return (stripeEvent.Id, stripeEvent.Type, objectJson);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Webhook signature verification failed");
            throw new WebhookProcessingException("Invalid webhook signature", ex);
        }
    }
}
