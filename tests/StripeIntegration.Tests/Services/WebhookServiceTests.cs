using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using StripeIntegration.Application.Interfaces;
using StripeIntegration.Application.Services;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Tests.Services;

public class WebhookServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<IStripeAdapter> _stripeMock;
    private readonly Mock<IAuditService> _auditMock;
    private readonly Mock<ILogger<WebhookService>> _loggerMock;
    private readonly IConfiguration _config;
    private readonly WebhookService _sut;

    public WebhookServiceTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _stripeMock = new Mock<IStripeAdapter>();
        _auditMock = new Mock<IAuditService>();
        _loggerMock = new Mock<ILogger<WebhookService>>();

        var configData = new Dictionary<string, string?>
        {
            ["Stripe:WebhookSecret"] = "whsec_test_secret"
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(configData).Build();

        _sut = new WebhookService(_uowMock.Object, _stripeMock.Object, _auditMock.Object, _config, _loggerMock.Object);
    }

    [Fact]
    public async Task ProcessWebhookAsync_InvalidSignature_ReturnsFailure()
    {
        // Arrange
        _stripeMock.Setup(s => s.ConstructAndVerifyEvent(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new Exception("Invalid signature"));

        // Act
        var result = await _sut.ProcessWebhookAsync("{}", "invalid_sig");

        // Assert
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Signature verification failed");
    }

    [Fact]
    public async Task ProcessWebhookAsync_DuplicateEvent_ReturnsAlreadyProcessed()
    {
        // Arrange
        _stripeMock.Setup(s => s.ConstructAndVerifyEvent(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(("evt_test_123", "checkout.session.completed", "{}"));

        _uowMock.Setup(u => u.WebhookEvents.ExistsAsync("evt_test_123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _sut.ProcessWebhookAsync("{}", "valid_sig");

        // Assert
        result.Success.Should().BeTrue();
        result.Message.Should().Be("Already processed");
    }

    [Fact]
    public async Task ProcessWebhookAsync_NewCheckoutCompleted_ProcessesSuccessfully()
    {
        // Arrange
        var sessionId = "cs_test_session";
        var checkoutJson = $$"""{"id":"{{sessionId}}","mode":"payment","payment_intent":"pi_test123"}""";

        _stripeMock.Setup(s => s.ConstructAndVerifyEvent(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(("evt_test_456", "checkout.session.completed", checkoutJson));

        _uowMock.Setup(u => u.WebhookEvents.ExistsAsync("evt_test_456", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _uowMock.Setup(u => u.WebhookEvents.AddAsync(It.IsAny<WebhookEvent>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebhookEvent w, CancellationToken _) => w);

        var payment = new Payment
        {
            StripeSessionId = sessionId,
            Status = PaymentStatus.Pending,
            AmountInCents = 5000,
            Currency = "cad"
        };
        _uowMock.Setup(u => u.Payments.GetByStripeSessionIdAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _sut.ProcessWebhookAsync("{}", "valid_sig");

        // Assert
        result.Success.Should().BeTrue();
        result.Message.Should().Be("Processed");

        _uowMock.Verify(u => u.Payments.UpdateAsync(
            It.Is<Payment>(p => p.Status == PaymentStatus.Succeeded && p.StripePaymentIntentId == "pi_test123"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessWebhookAsync_UnhandledEventType_ProcessesWithoutError()
    {
        // Arrange
        _stripeMock.Setup(s => s.ConstructAndVerifyEvent(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(("evt_test_789", "some.unknown.event", "{}"));

        _uowMock.Setup(u => u.WebhookEvents.ExistsAsync("evt_test_789", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _uowMock.Setup(u => u.WebhookEvents.AddAsync(It.IsAny<WebhookEvent>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebhookEvent w, CancellationToken _) => w);

        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _sut.ProcessWebhookAsync("{}", "valid_sig");

        // Assert
        result.Success.Should().BeTrue();
    }
}
