using StripeIntegration.Domain.Entities;

namespace StripeIntegration.Domain.Interfaces;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
}
