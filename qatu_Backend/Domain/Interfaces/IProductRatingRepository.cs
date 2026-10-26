using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces;

public interface IProductRatingRepository
    : IRepository<ProductRating, int>
{
    Task<ProductRating?> GetByUserAndProductAsync(
        Guid userId,
        int productId,
        CancellationToken cancellationToken = default);

    Task<bool> HasUserRatedProductAsync(
        Guid userId,
        int productId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyCollection<ProductRating> Items, int TotalCount)>
        GetByProductAsync(
            int productId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<(double Average, int TotalCount)> GetSummaryAsync(
        int productId,
        CancellationToken cancellationToken = default);
}
