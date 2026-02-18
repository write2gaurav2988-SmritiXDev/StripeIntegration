namespace StripeIntegration.Domain.Enums;

public enum WebhookEventStatus
{
    Received = 0,
    Processing = 1,
    Processed = 2,
    Failed = 3,
    Skipped = 4
}
