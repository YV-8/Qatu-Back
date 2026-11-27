using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IPublicSellerService
{
    Task<PublicSellerProfileDto?> GetAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default);
}
