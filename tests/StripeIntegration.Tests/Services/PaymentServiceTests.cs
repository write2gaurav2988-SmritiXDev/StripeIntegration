using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using StripeIntegration.Application.DTOs;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Application.Services;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Exceptions;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Tests.Services;

public class PaymentServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<IStripeAdapter> _stripeMock;
    private readonly Mock<IAuditService> _auditMock;
    private readonly Mock<ILogger<PaymentService>> _loggerMock;
    private readonly PaymentService _sut;

    public PaymentServiceTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _stripeMock = new Mock<IStripeAdapter>();
        _auditMock = new Mock<IAuditService>();
        _loggerMock = new Mock<ILogger<PaymentService>>();

        _sut = new PaymentService(_uowMock.Object, _stripeMock.Object, _auditMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task CreateCheckoutSessionAsync_ValidRequest_ReturnsSession()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            StripeCustomerId = "cus_test123",
            Email = "test@example.com"
        };
        var request = new CreateCheckoutSessionRequest(5000, "cad", "Test Product", "A test item", null);

        _uowMock.Setup(u => u.Customers.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(customer);

        _stripeMock.Setup(s => s.CreateOneTimeCheckoutSessionAsync(
                customer.StripeCustomerId, 5000, "cad", "Test Product", "A test item",
                null, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(("cs_test_session_id", "https://checkout.stripe.com/test"));

        _uowMock.Setup(u => u.Payments.AddAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment p, CancellationToken _) => p);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _sut.CreateCheckoutSessionAsync(userId, request);

        // Assert
        result.Should().NotBeNull();
        result.SessionId.Should().Be("cs_test_session_id");
        result.Url.Should().Be("https://checkout.stripe.com/test");
        result.PaymentId.Should().NotBeEmpty();

        _uowMock.Verify(u => u.Payments.AddAsync(It.Is<Payment>(p =>
            p.AmountInCents == 5000 &&
            p.Currency == "cad" &&
            p.Status == PaymentStatus.Pending), It.IsAny<CancellationToken>()), Times.Once);

        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateCheckoutSessionAsync_NoCustomer_ThrowsEntityNotFound()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var request = new CreateCheckoutSessionRequest(5000, "cad", "Test", null, null);

        _uowMock.Setup(u => u.Customers.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null);

        // Act & Assert
        await _sut.Invoking(s => s.CreateCheckoutSessionAsync(userId, request))
            .Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task GetPaymentAsync_Exists_ReturnsDto()
    {
        // Arrange
        var paymentId = Guid.NewGuid();
        var payment = new Payment
        {
            Id = paymentId,
            CustomerId = Guid.NewGuid(),
            StripeSessionId = "cs_test123",
            AmountInCents = 2500,
            Currency = "cad",
            Status = PaymentStatus.Succeeded,
            Description = "Test payment"
        };

        _uowMock.Setup(u => u.Payments.GetByIdAsync(paymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        // Act
        var result = await _sut.GetPaymentAsync(paymentId);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(paymentId);
        result.AmountInCents.Should().Be(2500);
        result.Status.Should().Be("Succeeded");
    }

    [Fact]
    public async Task GetPaymentAsync_NotFound_ReturnsNull()
    {
        // Arrange
        _uowMock.Setup(u => u.Payments.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        // Act
        var result = await _sut.GetPaymentAsync(Guid.NewGuid());

        // Assert
        result.Should().BeNull();
    }
}
