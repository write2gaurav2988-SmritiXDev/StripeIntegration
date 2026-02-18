using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using StripeIntegration.Application.Services;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Enums;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Tests.Services;

public class AuditServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<ILogger<AuditService>> _loggerMock;
    private readonly AuditService _sut;

    public AuditServiceTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _loggerMock = new Mock<ILogger<AuditService>>();
        _sut = new AuditService(_uowMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task LogAsync_PersistsAuditEntry()
    {
        // Arrange
        var userId = Guid.NewGuid();

        _uowMock.Setup(u => u.AuditLogs.AddAsync(It.IsAny<AuditLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditLog a, CancellationToken _) => a);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        await _sut.LogAsync(userId, AuditAction.PaymentCreated, "Payment", "pay_123",
            "{\"amount\":5000}", "corr_abc", "127.0.0.1");

        // Assert
        _uowMock.Verify(u => u.AuditLogs.AddAsync(
            It.Is<AuditLog>(a =>
                a.UserId == userId &&
                a.Action == AuditAction.PaymentCreated &&
                a.EntityType == "Payment" &&
                a.EntityId == "pay_123" &&
                a.CorrelationId == "corr_abc"),
            It.IsAny<CancellationToken>()), Times.Once);

        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LogAsync_NullUserId_StillPersists()
    {
        // Arrange
        _uowMock.Setup(u => u.AuditLogs.AddAsync(It.IsAny<AuditLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditLog a, CancellationToken _) => a);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        await _sut.LogAsync(null, AuditAction.WebhookProcessed, "WebhookEvent", "evt_123");

        // Assert
        _uowMock.Verify(u => u.AuditLogs.AddAsync(
            It.Is<AuditLog>(a => a.UserId == null && a.Action == AuditAction.WebhookProcessed),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
