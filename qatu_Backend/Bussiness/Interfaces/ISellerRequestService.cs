using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ISellerRequestService
{
    Task<SellerRequestDto> CreateAsync(
        Guid userId,
        string userName,
        string title,
        string phoneNumber,
        string description,
        IReadOnlyCollection<SellerSocialNetworkDto>? socialNetworks,
        CancellationToken cancellationToken = default);
}
