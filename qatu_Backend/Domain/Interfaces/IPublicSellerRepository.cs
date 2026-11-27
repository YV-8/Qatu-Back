using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces;

public interface IPublicSellerRepository
{
    Task<SellerProfile?> GetApprovedAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default);
}
