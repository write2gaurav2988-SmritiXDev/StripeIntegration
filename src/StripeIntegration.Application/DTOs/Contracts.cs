namespace StripeIntegration.Application.DTOs;

// ─────────────── Auth ───────────────
public record RegisterRequest(string Email, string Password, string FullName);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, string Email, string Role, DateTime ExpiresAtUtc);

// ─────────────── Payment ───────────────
public record CreateCheckoutSessionRequest(
    long AmountInCents,
    string Currency,
    string ProductName,
    string? Description,
    Dictionary<string, string>? Metadata);

public record CheckoutSessionResponse(
    string SessionId,
    string Url,
    Guid PaymentId);

public record PaymentDto(
    Guid Id,
    Guid CustomerId,
    string StripeSessionId,
    string? StripePaymentIntentId,
    long AmountInCents,
    string Currency,
    string Status,
    string? Description,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc);

// ─────────────── Subscription ───────────────
public record CreateSubscriptionCheckoutRequest(
    string PriceId,
    string? TrialPeriodDays);

public record SubscriptionCheckoutResponse(
    string SessionId,
    string Url);

public record SubscriptionDto(
    Guid Id,
    Guid CustomerId,
    string StripeSubscriptionId,
    string StripePriceId,
    string Status,
    DateTime? CurrentPeriodStartUtc,
    DateTime? CurrentPeriodEndUtc,
    bool CancelAtPeriodEnd,
    DateTime CreatedAtUtc);

// ─────────────── Customer ───────────────
public record CustomerDto(
    Guid Id,
    Guid UserId,
    string StripeCustomerId,
    string Email,
    string? Name,
    string Currency);

// ─────────────── Webhook ───────────────
public record WebhookResult(bool Success, string Message);

// ─────────────── Audit ───────────────
public record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string Action,
    string EntityType,
    string? EntityId,
    string? DetailsJson,
    string? CorrelationId,
    DateTime CreatedAtUtc);

// ─────────────── API Envelope ───────────────
public record ApiResponse<T>(bool Success, T? Data, string? Error = null);
public record ApiErrorResponse(bool Success, string Error, string? Code = null);
