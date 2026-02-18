using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Immutable audit trail entry. Once written, never updated.
/// </summary>
public class AuditLog : BaseEntity
{
    public Guid? UserId { get; set; }
    public AuditAction Action { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? DetailsJson { get; set; }
    public string? CorrelationId { get; set; }
    public string? IpAddress { get; set; }

    // Navigation
    public User? User { get; set; }
}
