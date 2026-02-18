using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Exceptions;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUnitOfWork _uow;
    private readonly IStripeAdapter _stripe;
    private readonly IAuditService _audit;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUnitOfWork uow,
        IStripeAdapter stripe,
        IAuditService audit,
        IConfiguration config,
        ILogger<AuthService> logger)
    {
        _uow = uow;
        _stripe = stripe;
        _audit = audit;
        _config = config;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation("Registering user {Email}", request.Email);

        var existing = await _uow.Users.GetByEmailAsync(request.Email, ct);
        if (existing is not null)
            throw new DuplicateEntityException(nameof(User), request.Email);

        // Hash password
        var passwordHash = HashPassword(request.Password);

        var user = new User
        {
            Email = request.Email,
            PasswordHash = passwordHash,
            FullName = request.FullName,
            Role = UserRole.User
        };
        await _uow.Users.AddAsync(user, ct);

        // Create Stripe customer
        var stripeCustomerId = await _stripe.CreateCustomerAsync(request.Email, request.FullName, ct);

        var customer = new Customer
        {
            UserId = user.Id,
            StripeCustomerId = stripeCustomerId,
            Email = request.Email,
            Name = request.FullName
        };
        await _uow.Customers.AddAsync(customer, ct);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(user.Id, AuditAction.UserRegistered, nameof(User), user.Id.ToString(), ct: ct);

        var token = GenerateJwtToken(user);
        var expiry = DateTime.UtcNow.AddHours(GetTokenExpiryHours());

        return new AuthResponse(token, user.Email, user.Role.ToString(), expiry);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation("Login attempt for {Email}", request.Email);

        var user = await _uow.Users.GetByEmailAsync(request.Email, ct)
            ?? throw new AuthenticationException("Invalid email or password.");

        if (!VerifyPassword(request.Password, user.PasswordHash))
            throw new AuthenticationException("Invalid email or password.");

        if (!user.IsActive)
            throw new AuthenticationException("Account is deactivated.");

        await _audit.LogAsync(user.Id, AuditAction.UserLoggedIn, nameof(User), user.Id.ToString(), ct: ct);

        var token = GenerateJwtToken(user);
        var expiry = DateTime.UtcNow.AddHours(GetTokenExpiryHours());

        return new AuthResponse(token, user.Email, user.Role.ToString(), expiry);
    }

    private string GenerateJwtToken(User user)
    {
        var key = _config["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret not configured");

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("full_name", user.FullName)
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "StripeIntegration",
            audience: _config["Jwt:Audience"] ?? "StripeIntegration",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(GetTokenExpiryHours()),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private int GetTokenExpiryHours() =>
        int.TryParse(_config["Jwt:ExpiryHours"], out var hours) ? hours : 24;

    private static string HashPassword(string password)
    {
        using var hmac = new HMACSHA512();
        var salt = hmac.Key;
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split(':');
        if (parts.Length != 2) return false;

        var salt = Convert.FromBase64String(parts[0]);
        var hash = Convert.FromBase64String(parts[1]);

        using var hmac = new HMACSHA512(salt);
        var computedHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));
        return CryptographicOperations.FixedTimeEquals(computedHash, hash);
    }
}
