using System.Text.Json;
using Microsoft.Extensions.Logging;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Application.Services;

public sealed class AuditService : IAuditService
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<AuditService> _logger;

    public AuditService(IUnitOfWork uow, ILogger<AuditService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task LogAsync(
        Guid? userId,
        AuditAction action,
        string entityType,
        string? entityId = null,
        string? detailsJson = null,
        string? correlationId = null,
        string? ipAddress = null,
        CancellationToken ct = default)
    {
        var log = new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = detailsJson,
            CorrelationId = correlationId,
            IpAddress = ipAddress
        };

        await _uow.AuditLogs.AddAsync(log, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "AUDIT | Action={Action} Entity={EntityType}({EntityId}) UserId={UserId} CorrelationId={CorrelationId}",
            action, entityType, entityId, userId, correlationId);
    }
}
