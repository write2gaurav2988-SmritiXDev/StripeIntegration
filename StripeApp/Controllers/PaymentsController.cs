using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;

namespace StripeApp.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService) => _paymentService = paymentService;

    /// <summary>Create a one-time payment checkout session.</summary>
    [HttpPost("checkout")]
    public async Task<IActionResult> CreateCheckout([FromBody] CreateCheckoutSessionRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var result = await _paymentService.CreateCheckoutSessionAsync(userId, request, ct);
        return Ok(new ApiResponse<CheckoutSessionResponse>(true, result));
    }

    /// <summary>Get a specific payment by ID.</summary>
    [HttpGet("{paymentId:guid}")]
    public async Task<IActionResult> GetPayment(Guid paymentId, CancellationToken ct)
    {
        var result = await _paymentService.GetPaymentAsync(paymentId, ct);
        return result is null ? NotFound() : Ok(new ApiResponse<PaymentDto>(true, result));
    }

    /// <summary>Get all payments for a customer.</summary>
    [HttpGet("customer/{customerId:guid}")]
    public async Task<IActionResult> GetByCustomer(Guid customerId, CancellationToken ct)
    {
        var result = await _paymentService.GetPaymentsByCustomerAsync(customerId, ct);
        return Ok(new ApiResponse<IReadOnlyList<PaymentDto>>(true, result));
    }

    /// <summary>Stripe redirects here after successful checkout.</summary>
    [HttpGet("success")]
    [AllowAnonymous]
    public IActionResult Success([FromQuery] string session_id)
        => Ok(new ApiResponse<object>(true, new { message = "Payment successful!", session_id }));

    /// <summary>Stripe redirects here after canceled checkout.</summary>
    [HttpGet("cancel")]
    [AllowAnonymous]
    public IActionResult Cancel()
        => Ok(new ApiResponse<object>(true, new { message = "Payment canceled." }));

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? throw new UnauthorizedAccessException("User ID not found in token."));
}
