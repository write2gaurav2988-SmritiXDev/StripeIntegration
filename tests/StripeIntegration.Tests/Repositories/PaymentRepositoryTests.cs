using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Infrastructure.Persistence;
using StripeIntegration.Infrastructure.Persistence.Repositories;

namespace StripeIntegration.Tests.Repositories;

public class PaymentRepositoryTests : IDisposable
{
    private readonly AppDbContext _context;
    private readonly PaymentRepository _sut;

    public PaymentRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _sut = new PaymentRepository(_context);
    }

    [Fact]
    public async Task AddAsync_ValidPayment_PersistsCorrectly()
    {
        // Arrange
        var user = new User { Email = "test@test.com", PasswordHash = "hash", FullName = "Test" };
        _context.Users.Add(user);
        var customer = new Customer { UserId = user.Id, StripeCustomerId = "cus_test", Email = "test@test.com" };
        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();

        var payment = new Payment
        {
            CustomerId = customer.Id,
            StripeSessionId = "cs_test_123",
            AmountInCents = 5000,
            Currency = "cad",
            Status = PaymentStatus.Pending
        };

        // Act
        await _sut.AddAsync(payment);
        await _context.SaveChangesAsync();

        // Assert
        var retrieved = await _sut.GetByIdAsync(payment.Id);
        retrieved.Should().NotBeNull();
        retrieved!.StripeSessionId.Should().Be("cs_test_123");
        retrieved.AmountInCents.Should().Be(5000);
    }

    [Fact]
    public async Task GetByStripeSessionIdAsync_Exists_ReturnsPayment()
    {
        // Arrange
        var user = new User { Email = "s@test.com", PasswordHash = "hash", FullName = "Test" };
        _context.Users.Add(user);
        var customer = new Customer { UserId = user.Id, StripeCustomerId = "cus_s", Email = "s@test.com" };
        _context.Customers.Add(customer);

        var payment = new Payment
        {
            CustomerId = customer.Id,
            StripeSessionId = "cs_unique_session",
            AmountInCents = 3000,
            Currency = "cad",
            Status = PaymentStatus.Pending
        };
        _context.Payments.Add(payment);
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.GetByStripeSessionIdAsync("cs_unique_session");

        // Assert
        result.Should().NotBeNull();
        result!.AmountInCents.Should().Be(3000);
    }

    [Fact]
    public async Task GetByCustomerIdAsync_ReturnsAllForCustomer()
    {
        // Arrange
        var user = new User { Email = "c@test.com", PasswordHash = "hash", FullName = "Test" };
        _context.Users.Add(user);
        var customer = new Customer { UserId = user.Id, StripeCustomerId = "cus_c", Email = "c@test.com" };
        _context.Customers.Add(customer);

        _context.Payments.AddRange(
            new Payment { CustomerId = customer.Id, StripeSessionId = "cs_1", AmountInCents = 1000, Currency = "cad" },
            new Payment { CustomerId = customer.Id, StripeSessionId = "cs_2", AmountInCents = 2000, Currency = "cad" }
        );
        await _context.SaveChangesAsync();

        // Act
        var results = await _sut.GetByCustomerIdAsync(customer.Id);

        // Assert
        results.Should().HaveCount(2);
    }

    public void Dispose() => _context.Dispose();
}
