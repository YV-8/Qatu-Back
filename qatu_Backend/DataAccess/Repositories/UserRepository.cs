using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.DataAccess.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<User?> GetByExternalIdentityIdAsync(
        string externalIdentityIdAsync,
        CancellationToken cancellationToken = default) =>
        _context.Users
            .AsNoTracking()
            .Include(user => user.SellerProfile)
            .FirstOrDefaultAsync(
                user => user.ExternalIdentityId == externalIdentityIdAsync,
                cancellationToken);

    public Task<User?> GetWithSellerProfileAsync(
        Guid userID,
        CancellationToken cancellationToken = default) =>
        _context.Users
            .AsNoTracking()
            .Include(user => user.SellerProfile)
            .FirstOrDefaultAsync(
                user => user.UserId == userID,
                cancellationToken);
}
