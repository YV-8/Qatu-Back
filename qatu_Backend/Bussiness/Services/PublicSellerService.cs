using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class PublicSellerService(IPublicSellerRepository repository) : IPublicSellerService
{
    public async Task<PublicSellerProfileDto?> GetAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default)
    {
        var seller = await repository.GetApprovedAsync(sellerId, cancellationToken);
        return seller is null ? null : new PublicSellerProfileDto(
            seller.SellerId,
            string.IsNullOrWhiteSpace(seller.Title) ? seller.User.DisplayName : seller.Title,
            seller.User.DisplayName,
            seller.Description,
            seller.User.AvatarUrl,
            new RatingSummaryDto(
                seller.RatingCount == 0 ? null : seller.RatingAverage,
                seller.RatingCount));
    }
}
