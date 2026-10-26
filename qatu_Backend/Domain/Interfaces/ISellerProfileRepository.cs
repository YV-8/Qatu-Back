using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Interfaces;

public interface ISellerProfileRepository
{
    Task<SellerProfile?> GetWithUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsApprovedAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyCollection<SellerProfile> Items, int TotalCount)>
        GetByStatusAsync(
            SellerStatus status,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);
}