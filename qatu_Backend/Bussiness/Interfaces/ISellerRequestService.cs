using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ISellerRequestService
{
    Task<SellerRequestDto?> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SellerRequestPageDto> ListAsync(
        string? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<SellerRequestDto?> GetByIdAsync(
        int sellerRequestId,
        CancellationToken cancellationToken = default);

    Task<SellerRequestDto> CreateAsync(
        Guid userId,
        string userName,
        string title,
        string phoneNumber,
        string description,
        IReadOnlyCollection<SellerSocialNetworkDto>? socialNetworks,
        CancellationToken cancellationToken = default);

    Task<SellerRequestDecisionDto> ApproveAsync(
        int sellerRequestId,
        Guid adminUserId,
        CancellationToken cancellationToken = default);

    Task<SellerRequestDecisionDto> RejectAsync(
        int sellerRequestId,
        Guid adminUserId,
        string? reason,
        CancellationToken cancellationToken = default);
}
