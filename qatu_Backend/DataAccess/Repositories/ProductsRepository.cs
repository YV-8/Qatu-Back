using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.DataAccess.Repositories;

public class ProductRepository
    : Repository<Product, int>, IProductRepository
{
    public ProductRepository(ApplicationDbContext context)
        : base(context)
    {
    }

    public async Task<(IReadOnlyCollection<ProductListItem> Items, int TotalCount)>
        GetPagedAsync(
            int page,
            int pageSize,
            int? categoryId,
            ProductStatus status,
            CancellationToken cancellationToken = default)
    {
        var query = _context.Products
            .AsNoTracking()
            .Where(product => product.Status == status
                && product.Seller.Status == SellerStatus.Approved);

        if (categoryId.HasValue)
        {
            query = query.Where(product =>
                product.Categories.Any(category =>
                    category.CategoryId == categoryId.Value));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(product => product.CreatedAt)
            .ThenBy(product => product.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(product => new ProductListItem
            {
                ProductId = product.ProductId,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                StockQuantity = product.StockQuantity,
                MainImageUrl = product.Images
                    .OrderBy(image => image.DisplayOrder)
                    .Select(image => image.Url)
                    .FirstOrDefault(),
                Tags = product.Categories
                    .OrderBy(category => category.Name)
                    .Select(category => new ProductListCategory
                    {
                        CategoryId = category.CategoryId,
                        Name = category.Name
                    })
                    .ToList(),
                AverageRating = product.Ratings
                    .Select(rating => (double?)rating.Rating)
                    .Average() ?? 0,
                RatingCount = product.Ratings.Count
            })
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Product?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Products
            .AsNoTracking()
            .AsSplitQuery()
            .Include(product => product.Images)
            .Include(product => product.Categories)
            .Include(product => product.Ratings)
            .Include(product => product.Seller)
                .ThenInclude(seller => seller.User)
            .FirstOrDefaultAsync(
                product => product.ProductId == productId
                    && product.Status == ProductStatus.Published
                    && product.Seller.Status == SellerStatus.Approved,
                cancellationToken);
    }

    public async Task<IReadOnlyCollection<Product>> GetBySellerAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Products
            .AsNoTracking()
            .Where(product => product.SellerId == sellerId)
            .OrderByDescending(product => product.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyCollection<Product> Items, int TotalCount)>
        GetByCategoryAsync(
            int categoryId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = _context.Products
            .AsNoTracking()
            .Where(product => product.Categories.Any(category =>
                category.CategoryId == categoryId));

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(product => product.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
