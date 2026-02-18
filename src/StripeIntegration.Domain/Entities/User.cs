using StripeIntegration.Domain.Enums;

namespace StripeIntegration.Domain.Entities;

/// <summary>
/// Application user — independent of any external identity provider.
/// </summary>
public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public bool IsActive { get; set; } = true;

    /// <summary>Navigation to the linked Stripe customer record.</summary>
    public Customer? Customer { get; set; }
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
