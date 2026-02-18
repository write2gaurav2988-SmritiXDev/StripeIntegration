using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Structured audit trail writer.
/// </summary>
public interface IAuditService
{
    Task LogAsync(
        Guid? userId,
        AuditAction action,
        string entityType,
        string? entityId = null,
        string? detailsJson = null,
        string? correlationId = null,
        string? ipAddress = null,
        CancellationToken ct = default);
}
