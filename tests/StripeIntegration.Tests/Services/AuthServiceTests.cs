using FluentAssertions;
using Microsoft.Extensions.Configuration;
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

public class AuthServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<IStripeAdapter> _stripeMock;
    private readonly Mock<IAuditService> _auditMock;
    private readonly Mock<ILogger<AuthService>> _loggerMock;
    private readonly IConfiguration _config;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _stripeMock = new Mock<IStripeAdapter>();
        _auditMock = new Mock<IAuditService>();
        _loggerMock = new Mock<ILogger<AuthService>>();

        var configData = new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "TestSecretKey_AtLeast32Characters_Long_Enough!!!",
            ["Jwt:Issuer"] = "StripeIntegration",
            ["Jwt:Audience"] = "StripeIntegration",
            ["Jwt:ExpiryHours"] = "24"
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(configData).Build();

        _sut = new AuthService(_uowMock.Object, _stripeMock.Object, _auditMock.Object, _config, _loggerMock.Object);
    }

    [Fact]
    public async Task RegisterAsync_NewUser_ReturnsTokenAndCreatesCustomer()
    {
        // Arrange
        var request = new RegisterRequest("new@example.com", "SecureP@ss1", "John Doe");

        _uowMock.Setup(u => u.Users.GetByEmailAsync("new@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        _uowMock.Setup(u => u.Users.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken _) => u);

        _stripeMock.Setup(s => s.CreateCustomerAsync("new@example.com", "John Doe", It.IsAny<CancellationToken>()))
            .ReturnsAsync("cus_new_test123");

        _uowMock.Setup(u => u.Customers.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer c, CancellationToken _) => c);

        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _sut.RegisterAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.Token.Should().NotBeNullOrEmpty();
        result.Email.Should().Be("new@example.com");
        result.Role.Should().Be("User");
        result.ExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);

        _stripeMock.Verify(s => s.CreateCustomerAsync("new@example.com", "John Doe", It.IsAny<CancellationToken>()), Times.Once);
        _uowMock.Verify(u => u.Customers.AddAsync(
            It.Is<Customer>(c => c.StripeCustomerId == "cus_new_test123"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ThrowsDuplicateEntity()
    {
        // Arrange
        var request = new RegisterRequest("exists@example.com", "password", "Existing User");

        _uowMock.Setup(u => u.Users.GetByEmailAsync("exists@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Email = "exists@example.com" });

        // Act & Assert
        await _sut.Invoking(s => s.RegisterAsync(request))
            .Should().ThrowAsync<DuplicateEntityException>();
    }

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsToken()
    {
        // Arrange - We need to register first to get a proper hash, so we'll simulate
        var request = new LoginRequest("test@example.com", "TestPassword123");

        // Create a user with a known password hash
        var registerRequest = new RegisterRequest("test@example.com", "TestPassword123", "Test User");

        _uowMock.Setup(u => u.Users.GetByEmailAsync("test@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null); // For registration

        _uowMock.Setup(u => u.Users.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken _) => u);
        _stripeMock.Setup(s => s.CreateCustomerAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("cus_test");
        _uowMock.Setup(u => u.Customers.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer c, CancellationToken _) => c);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Register to get the hash
        var regResult = await _sut.RegisterAsync(registerRequest);

        // Now capture the user that was created during registration
        User? capturedUser = null;
        _uowMock.Setup(u => u.Users.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) => capturedUser = u)
            .ReturnsAsync((User u, CancellationToken _) => u);

        // Re-register to capture the user object
        _uowMock.Setup(u => u.Users.GetByEmailAsync("test@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        await _sut.RegisterAsync(registerRequest);

        // Now set up login
        _uowMock.Setup(u => u.Users.GetByEmailAsync("test@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(capturedUser);

        // Act
        var result = await _sut.LoginAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.Token.Should().NotBeNullOrEmpty();
        result.Email.Should().Be("test@example.com");
    }

    [Fact]
    public async Task LoginAsync_InvalidEmail_ThrowsAuthenticationException()
    {
        // Arrange
        _uowMock.Setup(u => u.Users.GetByEmailAsync("no@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        // Act & Assert
        await _sut.Invoking(s => s.LoginAsync(new LoginRequest("no@example.com", "password")))
            .Should().ThrowAsync<Domain.Exceptions.AuthenticationException>();
    }
}
