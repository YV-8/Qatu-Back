using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ISellerRequestService
{
    Task<SellerRequestDto?> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SellerRequestDto> CreateAsync(
        Guid userId,
        string userName,
        string title,
        string phoneNumber,
        string description,
        IReadOnlyCollection<SellerSocialNetworkDto>? socialNetworks,
        CancellationToken cancellationToken = default);
}
