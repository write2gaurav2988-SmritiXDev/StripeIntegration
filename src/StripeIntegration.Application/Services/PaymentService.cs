using System.Text.Json;
using Microsoft.Extensions.Logging;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Exceptions;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Application.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly IUnitOfWork _uow;
    private readonly IStripeAdapter _stripe;
    private readonly IAuditService _audit;
    private readonly ILogger<PaymentService> _logger;

    private const string SuccessUrlTemplate = "{0}/api/payments/success?session_id={{CHECKOUT_SESSION_ID}}";
    private const string CancelUrlTemplate = "{0}/api/payments/cancel";

    public PaymentService(
        IUnitOfWork uow,
        IStripeAdapter stripe,
        IAuditService audit,
        ILogger<PaymentService> logger)
    {
        _uow = uow;
        _stripe = stripe;
        _audit = audit;
        _logger = logger;
    }

    public async Task<CheckoutSessionResponse> CreateCheckoutSessionAsync(
        Guid userId,
        CreateCheckoutSessionRequest request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Creating checkout session for user {UserId}, amount {Amount} {Currency}",
            userId, request.AmountInCents, request.Currency);

        var customer = await _uow.Customers.GetByUserIdAsync(userId, ct)
            ?? throw new EntityNotFoundException(nameof(Customer), userId);

        var baseUrl = "http://localhost:5051"; // Configurable in production
        var successUrl = string.Format(SuccessUrlTemplate, baseUrl);
        var cancelUrl = string.Format(CancelUrlTemplate, baseUrl);

        var (sessionId, url) = await _stripe.CreateOneTimeCheckoutSessionAsync(
            customer.StripeCustomerId,
            request.AmountInCents,
            request.Currency,
            request.ProductName,
            request.Description,
            request.Metadata,
            successUrl,
            cancelUrl,
            ct);

        var payment = new Payment
        {
            CustomerId = customer.Id,
            StripeSessionId = sessionId,
            AmountInCents = request.AmountInCents,
            Currency = request.Currency,
            Status = PaymentStatus.Pending,
            Description = request.Description,
            MetadataJson = request.Metadata != null ? JsonSerializer.Serialize(request.Metadata) : null
        };

        await _uow.Payments.AddAsync(payment, ct);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, AuditAction.PaymentCreated, nameof(Payment), payment.Id.ToString(),
            JsonSerializer.Serialize(new { payment.AmountInCents, payment.Currency, sessionId }), ct: ct);

        _logger.LogInformation("Checkout session {SessionId} created for payment {PaymentId}", sessionId, payment.Id);

        return new CheckoutSessionResponse(sessionId, url, payment.Id);
    }

    public async Task<PaymentDto?> GetPaymentAsync(Guid paymentId, CancellationToken ct = default)
    {
        var payment = await _uow.Payments.GetByIdAsync(paymentId, ct);
        return payment is null ? null : MapToDto(payment);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetPaymentsByCustomerAsync(Guid customerId, CancellationToken ct = default)
    {
        var payments = await _uow.Payments.GetByCustomerIdAsync(customerId, ct);
        return payments.Select(MapToDto).ToList();
    }

    private static PaymentDto MapToDto(Payment p) => new(
        p.Id, p.CustomerId, p.StripeSessionId, p.StripePaymentIntentId,
        p.AmountInCents, p.Currency, p.Status.ToString(), p.Description,
        p.CreatedAtUtc, p.PaidAtUtc);
}
