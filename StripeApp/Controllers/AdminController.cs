using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Domain.Interfaces;

namespace StripeApp.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IUnitOfWork _uow;

    public AdminController(IUnitOfWork uow) => _uow = uow;

    /// <summary>Get all audit logs (admin only).</summary>
    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs(CancellationToken ct)
    {
        var logs = await _uow.AuditLogs.GetAllAsync(ct);
        var dtos = logs.Select(l => new AuditLogDto(
            l.Id, l.UserId, l.Action.ToString(), l.EntityType,
            l.EntityId, l.DetailsJson, l.CorrelationId, l.CreatedAtUtc)).ToList();
        return Ok(new ApiResponse<List<AuditLogDto>>(true, dtos));
    }

    /// <summary>Get all webhook events (admin only).</summary>
    [HttpGet("webhook-events")]
    public async Task<IActionResult> GetWebhookEvents(CancellationToken ct)
    {
        var events = await _uow.WebhookEvents.GetAllAsync(ct);
        return Ok(new ApiResponse<object>(true, events));
    }

    /// <summary>Get all users (admin only).</summary>
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken ct)
    {
        var users = await _uow.Users.GetAllAsync(ct);
        var safe = users.Select(u => new { u.Id, u.Email, u.FullName, Role = u.Role.ToString(), u.IsActive, u.CreatedAtUtc }).ToList();
        return Ok(new ApiResponse<object>(true, safe));
    }
}
