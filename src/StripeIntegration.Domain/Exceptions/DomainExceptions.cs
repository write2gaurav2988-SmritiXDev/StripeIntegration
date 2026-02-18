namespace StripeIntegration.Domain.Exceptions;

/// <summary>
/// Base domain exception. All domain-specific exceptions derive from this.
/// </summary>
public class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public DomainException(string code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }
}

public class EntityNotFoundException : DomainException
{
    public EntityNotFoundException(string entityName, object id)
        : base("ENTITY_NOT_FOUND", $"{entityName} with id '{id}' was not found.") { }
}

public class DuplicateEntityException : DomainException
{
    public DuplicateEntityException(string entityName, string key)
        : base("DUPLICATE_ENTITY", $"{entityName} with key '{key}' already exists.") { }
}

public class PaymentProcessingException : DomainException
{
    public PaymentProcessingException(string message)
        : base("PAYMENT_ERROR", message) { }

    public PaymentProcessingException(string message, Exception innerException)
        : base("PAYMENT_ERROR", message, innerException) { }
}

public class WebhookProcessingException : DomainException
{
    public WebhookProcessingException(string message)
        : base("WEBHOOK_ERROR", message) { }

    public WebhookProcessingException(string message, Exception innerException)
        : base("WEBHOOK_ERROR", message, innerException) { }
}

public class AuthenticationException : DomainException
{
    public AuthenticationException(string message)
        : base("AUTH_ERROR", message) { }
}
