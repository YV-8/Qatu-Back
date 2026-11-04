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
        decimal? minPrice = null,
        decimal? maxPrice = null,
        Guid? sellerId = null,
        ProductSort sort = ProductSort.Newest,
        CancellationToken cancellationToken = default);

    Task<bool> CategoryExistsAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<Product?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Product>> GetBySellerAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default);

    Task<SellerDashboardSnapshot?> GetDashboardByUserAsync(
        string externalIdentityId,
        int lowStockThreshold,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyCollection<Product> Items, int TotalCount)> GetByCategoryAsync(
        int categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}