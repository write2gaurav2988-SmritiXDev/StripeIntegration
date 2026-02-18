using Microsoft.EntityFrameworkCore;
using StripeIntegration.Domain.Entities;
using StripeIntegration.Domain.Interfaces;

namespace StripeIntegration.Infrastructure.Persistence.Repositories;

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(AppDbContext context) : base(context) { }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(u => u.Email == email, ct);
}
