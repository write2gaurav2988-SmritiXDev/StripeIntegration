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

public class SubscriptionServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<IStripeAdapter> _stripeMock;
    private readonly Mock<IAuditService> _auditMock;
    private readonly Mock<ILogger<SubscriptionService>> _loggerMock;
    private readonly SubscriptionService _sut;

    public SubscriptionServiceTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _stripeMock = new Mock<IStripeAdapter>();
        _auditMock = new Mock<IAuditService>();
        _loggerMock = new Mock<ILogger<SubscriptionService>>();

        _sut = new SubscriptionService(_uowMock.Object, _stripeMock.Object, _auditMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task CreateSubscriptionCheckoutAsync_ValidRequest_ReturnsSession()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            StripeCustomerId = "cus_test456",
            Email = "sub@example.com"
        };
        var request = new CreateSubscriptionCheckoutRequest("price_test123", null);

        _uowMock.Setup(u => u.Customers.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(customer);

        _stripeMock.Setup(s => s.CreateSubscriptionCheckoutSessionAsync(
                customer.StripeCustomerId, "price_test123",
                It.IsAny<string>(), It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(("cs_sub_test_id", "https://checkout.stripe.com/sub"));

        // Act
        var result = await _sut.CreateSubscriptionCheckoutAsync(userId, request);

        // Assert
        result.Should().NotBeNull();
        result.SessionId.Should().Be("cs_sub_test_id");
        result.Url.Should().Contain("checkout.stripe.com");
    }

    [Fact]
    public async Task CancelSubscriptionAsync_ExistingSubscription_CancelsSuccessfully()
    {
        // Arrange
        var subId = Guid.NewGuid();
        var subscription = new Subscription
        {
            Id = subId,
            StripeSubscriptionId = "sub_test789",
            Status = SubscriptionStatus.Active,
            CustomerId = Guid.NewGuid()
        };

        _uowMock.Setup(u => u.Subscriptions.GetByIdAsync(subId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(subscription);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        await _sut.CancelSubscriptionAsync(subId);

        // Assert
        _stripeMock.Verify(s => s.CancelSubscriptionAsync("sub_test789", It.IsAny<CancellationToken>()), Times.Once);
        _uowMock.Verify(u => u.Subscriptions.UpdateAsync(
            It.Is<Subscription>(s => s.Status == SubscriptionStatus.Canceled && s.CanceledAtUtc != null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelSubscriptionAsync_NotFound_ThrowsEntityNotFound()
    {
        // Arrange
        _uowMock.Setup(u => u.Subscriptions.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Subscription?)null);

        // Act & Assert
        await _sut.Invoking(s => s.CancelSubscriptionAsync(Guid.NewGuid()))
            .Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task GetSubscriptionAsync_Exists_ReturnsMappedDto()
    {
        // Arrange
        var sub = new Subscription
        {
            Id = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            StripeSubscriptionId = "sub_test",
            StripePriceId = "price_test",
            Status = SubscriptionStatus.Active,
            CancelAtPeriodEnd = false
        };

        _uowMock.Setup(u => u.Subscriptions.GetByIdAsync(sub.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sub);

        // Act
        var result = await _sut.GetSubscriptionAsync(sub.Id);

        // Assert
        result.Should().NotBeNull();
        result!.StripeSubscriptionId.Should().Be("sub_test");
        result.Status.Should().Be("Active");
    }
}
