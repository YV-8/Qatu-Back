using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.Domain.Interfaces;

public interface IProductRepository : IRepository<Product, int>
{
    Task<(IReadOnlyCollection<ProductListItem> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        int? categoryId,
        string? searchTerm,
        ProductStatus status,
        CancellationToken cancellationToken = default);

    Task<Product?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Product>> GetBySellerAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyCollection<Product> Items, int TotalCount)> GetByCategoryAsync(
        int categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}