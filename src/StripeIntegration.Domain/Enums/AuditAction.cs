namespace StripeIntegration.Domain.Enums;

public enum AuditAction
{
    PaymentCreated,
    PaymentSucceeded,
    PaymentFailed,
    PaymentRefunded,
    SubscriptionCreated,
    SubscriptionUpdated,
    SubscriptionCanceled,
    SubscriptionRenewed,
    CustomerCreated,
    CustomerUpdated,
    WebhookReceived,
    WebhookProcessed,
    WebhookFailed,
    UserLoggedIn,
    UserRegistered
}
