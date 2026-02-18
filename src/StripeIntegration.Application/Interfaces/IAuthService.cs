using StripeIntegration.Application.DTOs;

namespace StripeIntegration.Application.Interfaces;

/// <summary>
/// Auth service — JWT issuance and user management.
/// </summary>
public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
}
