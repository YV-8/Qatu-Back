using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByExternalIdentityIdAsync(
        string externalIdentityIdAsync,
        CancellationToken cancellationToken = default
    );
    Task<User?> GetWithSellerProfileAsync(
        Guid userID,
        CancellationToken cancellationToken = default
    );
}