using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.Domain.Interfaces;

public interface IProductRepository : IRepository<Product, int>
{
    IQueryable<Product> GetPublishedProducts();

    Task<Product?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

    IQueryable<Product> GetBySeller(Guid sellerId);

    Task<SellerDashboardSnapshot?> GetDashboardByUserAsync(
        string externalIdentityId,
        int lowStockThreshold,
        CancellationToken cancellationToken = default);

    Task<SellerProfile?> GetApprovedSellerAsync(
    Guid sellerId,
    CancellationToken cancellationToken = default);
    Task<Product?> GetByIdDetailsSellerAsync(
        int id, 
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Category>> GetOrCreateCategoriesAsync(
        IReadOnlyCollection<int>? categoryIds,
        IReadOnlyCollection<string>? categoryNames,
        CancellationToken cancellationToken = default);

    Task<SellerProfile?> GetDefaultApprovedSellerAsync(
        CancellationToken cancellationToken = default);

    Task<Product> CreateProductAsync(
        Product product,
        CancellationToken cancellationToken = default);
}