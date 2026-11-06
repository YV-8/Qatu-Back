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
        string? searchTerm,
        ProductStatus status,
        decimal? minPrice = null,
        decimal? maxPrice = null,
        Guid? sellerId = null,
        ProductSort sort = ProductSort.Newest,
        CancellationToken cancellationToken = default)
    {
        string? tsQuery = null;

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var tokens = searchTerm
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => new string(t.Where(char.IsLetterOrDigit).ToArray()))
                .Where(t => t.Length > 0)
                .Select(t => $"{t}:*")
                .ToList();

            if (tokens.Count == 0)
            {
                return (new List<ProductListItem>(), 0);
            }

            tsQuery = string.Join(" & ", tokens);
        }

        IQueryable<Product> source = tsQuery is null
            ? _context.Products
            : _context.Products.FromSqlInterpolated($"""
        SELECT *
        FROM "Products"
        WHERE to_tsvector('spanish',
                public.f_unaccent("Name" || ' ' || coalesce("Description", '')))
                @@ to_tsquery('spanish', public.f_unaccent({tsQuery}))
        """);

        var query = ApplyPublicVisibility(source, status);

        if (categoryId.HasValue)
        {
            query = query.Where(product =>
                product.Categories.Any(category =>
                    category.CategoryId == categoryId.Value));
        }

        if (minPrice.HasValue)
        {
            query = query.Where(product => product.Price >= minPrice.Value);
        }

        if (maxPrice.HasValue)
        {
            query = query.Where(product => product.Price <= maxPrice.Value);
        }

        if (sellerId.HasValue)
        {
            query = query.Where(product => product.SellerId == sellerId.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .ApplySort(sort)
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

    public IQueryable<Product> GetPublishedProducts() =>
        ApplyPublicVisibility(_context.Products.AsNoTracking(), ProductStatus.Published);

    private static IQueryable<Product> ApplyPublicVisibility(
        IQueryable<Product> source,
        ProductStatus status) =>
        source.Where(product => product.Status == status
            && product.Seller.Status == SellerStatus.Approved);

    public Task<bool> CategoryExistsAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        return _context.Categories
            .AnyAsync(category => category.CategoryId == categoryId, cancellationToken);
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
    ProductStatus? status = null,
    CancellationToken cancellationToken = default)
    {
        var query = _context.Products
            .AsNoTracking()
            .AsSplitQuery()
            .Include(product => product.Images)
            .Include(product => product.Categories)
            .Where(product => product.SellerId == sellerId);

        if (status.HasValue)
        {
            query = query.Where(product => product.Status == status.Value);
        }

        return await query
            .OrderByDescending(product => product.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<SellerDashboardSnapshot?> GetDashboardByUserAsync(
        string externalIdentityId,
        int lowStockThreshold,
        CancellationToken cancellationToken = default)
    {
        var workspace = await _context.SellerProfiles
            .AsNoTracking()
            .Where(seller => seller.User.ExternalIdentityId == externalIdentityId)
            .Select(seller => new
            {
                seller.SellerId,
                StoreName = seller.User.DisplayName,
                seller.Status
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (workspace is null)
        {
            return null;
        }

        var products = _context.Products
            .AsNoTracking()
            .Where(product => product.SellerId == workspace.SellerId);

        var counts = await products
            .GroupBy(product => product.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var lowStock = await products
            .Where(product => product.StockQuantity > 0
                && product.StockQuantity <= lowStockThreshold)
            .OrderBy(product => product.StockQuantity)
            .ThenBy(product => product.Name)
            .Select(product => new SellerStockItem
            {
                ProductId = product.ProductId,
                Name = product.Name,
                StockQuantity = product.StockQuantity
            })
            .ToListAsync(cancellationToken);

        var outOfStock = await products
            .Where(product => product.StockQuantity == 0)
            .OrderBy(product => product.Name)
            .Select(product => new SellerStockItem
            {
                ProductId = product.ProductId,
                Name = product.Name,
                StockQuantity = product.StockQuantity
            })
            .ToListAsync(cancellationToken);

        return new SellerDashboardSnapshot
        {
            SellerId = workspace.SellerId,
            StoreName = workspace.StoreName,
            SellerStatus = workspace.Status,
            CountsByStatus = counts.ToDictionary(
                count => count.Status,
                count => count.Count),
            LowStock = lowStock,
            OutOfStock = outOfStock
        };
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

    public async Task<Product?> GetByIdDetailsSellerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Products
            .Include(product => product.Images)
            .Include(product => product.Categories)
            .Include(product => product.Seller)
            .FirstOrDefaultAsync(product => product.ProductId == id, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Category>> GetOrCreateCategoriesAsync(
        IReadOnlyCollection<int>? categoryIds,
        IReadOnlyCollection<string>? categoryNames,
        CancellationToken cancellationToken = default)
    {
        var result = new List<Category>();

        if (categoryIds is not null && categoryIds.Count > 0)
        {
            var existingById = await _context.Categories
                .Where(c => categoryIds.Contains(c.CategoryId))
                .ToListAsync(cancellationToken);
            result.AddRange(existingById);
        }

        if (categoryNames is not null && categoryNames.Count > 0)
        {
            foreach (var rawName in categoryNames)
            {
                var trimmed = rawName?.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    continue;
                }

                var existing = await _context.Categories
                    .FirstOrDefaultAsync(c => c.Name.ToLower() == trimmed.ToLower(), cancellationToken);

                if (existing is not null)
                {
                    if (result.All(c => c.CategoryId != existing.CategoryId))
                    {
                        result.Add(existing);
                    }
                }
                else
                {
                    var newCat = new Category { Name = trimmed };
                    await _context.Categories.AddAsync(newCat, cancellationToken);
                    result.Add(newCat);
                }
            }
        }

        return result;
    }

    public async Task<SellerProfile?> GetDefaultApprovedSellerAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.SellerProfiles
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Status == SellerStatus.Approved, cancellationToken);
    }

    public async Task<Product> CreateProductAsync(
        Product product,
        CancellationToken cancellationToken = default)
    {
        await _context.Products.AddAsync(product, cancellationToken);
        return product;
    }

    public async Task<SellerProfile?> GetApprovedSellerAsync(
    Guid sellerId,
    CancellationToken cancellationToken = default)
    {
        return await _context.SellerProfiles
            .Include(s => s.User)
            .FirstOrDefaultAsync(
                s => s.SellerId == sellerId && s.Status == SellerStatus.Approved,
                cancellationToken);
    }
}