using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── User ──
        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.PasswordHash).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(256);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(50);
        });

        // ── Customer ──
        modelBuilder.Entity<Customer>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.StripeCustomerId).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique();
            e.Property(x => x.StripeCustomerId).HasMaxLength(256).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("cad");
            e.HasOne(x => x.User).WithOne(u => u.Customer).HasForeignKey<Customer>(x => x.UserId);
        });

        // ── Payment ──
        modelBuilder.Entity<Payment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.StripeSessionId);
            e.HasIndex(x => x.StripePaymentIntentId);
            e.Property(x => x.StripeSessionId).HasMaxLength(512).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("cad");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
            e.HasOne(x => x.Customer).WithMany(c => c.Payments).HasForeignKey(x => x.CustomerId);
        });

        // ── Subscription ──
        modelBuilder.Entity<Subscription>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.StripeSubscriptionId).IsUnique();
            e.Property(x => x.StripeSubscriptionId).HasMaxLength(256).IsRequired();
            e.Property(x => x.StripePriceId).HasMaxLength(256).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
            e.HasOne(x => x.Customer).WithMany(c => c.Subscriptions).HasForeignKey(x => x.CustomerId);
        });

        // ── WebhookEvent ──
        modelBuilder.Entity<WebhookEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.StripeEventId).IsUnique();
            e.Property(x => x.StripeEventId).HasMaxLength(256).IsRequired();
            e.Property(x => x.EventType).HasMaxLength(256).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        });

        // ── AuditLog ──
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.CorrelationId);
            e.Property(x => x.Action).HasConversion<string>().HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(100);
            e.HasOne(x => x.User).WithMany(u => u.AuditLogs).HasForeignKey(x => x.UserId).IsRequired(false);
        });

        // ── IdempotencyKey ──
        modelBuilder.Entity<IdempotencyKey>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(512).IsRequired();
        });
    }
}
