using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;

namespace StripeApp.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;

    public SubscriptionsController(ISubscriptionService subscriptionService) =>
        _subscriptionService = subscriptionService;

    /// <summary>Create a subscription checkout session.</summary>
    [HttpPost("checkout")]
    public async Task<IActionResult> CreateCheckout(
        [FromBody] CreateSubscriptionCheckoutRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var result = await _subscriptionService.CreateSubscriptionCheckoutAsync(userId, request, ct);
        return Ok(new ApiResponse<SubscriptionCheckoutResponse>(true, result));
    }

    /// <summary>Get a subscription by ID.</summary>
    [HttpGet("{subscriptionId:guid}")]
    public async Task<IActionResult> GetSubscription(Guid subscriptionId, CancellationToken ct)
    {
        var result = await _subscriptionService.GetSubscriptionAsync(subscriptionId, ct);
        return result is null ? NotFound() : Ok(new ApiResponse<SubscriptionDto>(true, result));
    }

    /// <summary>Get all subscriptions for a customer.</summary>
    [HttpGet("customer/{customerId:guid}")]
    public async Task<IActionResult> GetByCustomer(Guid customerId, CancellationToken ct)
    {
        var result = await _subscriptionService.GetSubscriptionsByCustomerAsync(customerId, ct);
        return Ok(new ApiResponse<IReadOnlyList<SubscriptionDto>>(true, result));
    }

    /// <summary>Cancel a subscription.</summary>
    [HttpPost("{subscriptionId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid subscriptionId, CancellationToken ct)
    {
        await _subscriptionService.CancelSubscriptionAsync(subscriptionId, ct);
        return Ok(new ApiResponse<object>(true, new { message = "Subscription canceled." }));
    }

    /// <summary>Stripe redirects here after successful subscription checkout.</summary>
    [HttpGet("success")]
    [AllowAnonymous]
    public IActionResult Success([FromQuery] string session_id)
        => Ok(new ApiResponse<object>(true, new { message = "Subscription created!", session_id }));

    /// <summary>Stripe redirects here after canceled subscription checkout.</summary>
    [HttpGet("cancel")]
    [AllowAnonymous]
    public IActionResult CancelRedirect()
        => Ok(new ApiResponse<object>(true, new { message = "Subscription checkout canceled." }));

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? throw new UnauthorizedAccessException("User ID not found in token."));
}
