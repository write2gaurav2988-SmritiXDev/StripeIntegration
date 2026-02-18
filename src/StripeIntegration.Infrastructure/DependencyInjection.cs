using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Domain.Interfaces;
using StripeIntegration.Application.Services;
using StripeIntegration.Infrastructure.Persistence;
using StripeIntegration.Infrastructure.Persistence.Repositories;
using StripeIntegration.Infrastructure.Stripe;

namespace StripeIntegration.Infrastructure;

/// <summary>
/// Registers all Infrastructure + Application services in the DI container.
/// Called from Program.cs to keep the API layer thin.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // ── SQLite / EF Core ──
        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? "Data Source=stripe_integration.db";

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        // ── Repositories ──
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IWebhookEventRepository, WebhookEventRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IIdempotencyKeyRepository, IdempotencyKeyRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // ── Stripe adapter ──
        services.AddSingleton<IStripeAdapter, StripeAdapter>();

        // ── Application services ──
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IWebhookService, WebhookService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditService, AuditService>();

        return services;
    }
}
