using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Bussiness.Validators;
using System.Text.Json;

namespace qatu_Backend.Bussiness.Services;

public sealed class ProductService : IProductService
{
    private const double RatingPriorWeight = 5.0;
    private const double RatingPriorMean = 3.5;

    private readonly IProductRepository _productRepository;
    private readonly ICurrentSellerProvider _currentSeller;
    private readonly ApplicationDbContext? _db;
    private readonly IProductStockNotifier? _stockNotifier;

    public ProductService(
        IProductRepository productRepository,
        ICurrentSellerProvider currentSeller,
        ApplicationDbContext? db = null,
        IProductStockNotifier? stockNotifier = null)
    {
        _productRepository = productRepository;
        _currentSeller = currentSeller;
        _db = db;
        _stockNotifier = stockNotifier;
    }

    public IQueryable<ProductListItemDto> GetPublishedProducts() =>
        GetPublishedProducts(sort: null);

    public IQueryable<ProductListItemDto> GetPublishedProducts(string? sort)
    {
        var baseQuery = _productRepository.GetPublishedProducts();

        if (string.Equals(sort, "rating", StringComparison.OrdinalIgnoreCase))
        {
            baseQuery = baseQuery.OrderByDescending(product =>
                ((product.RatingCount > 0 ? product.RatingCount : product.Ratings.Count)
                    / ((product.RatingCount > 0 ? product.RatingCount : product.Ratings.Count) + RatingPriorWeight))
                * ((product.RatingCount > 0 ? product.RatingAverage : product.Ratings.Select(r => (double?)r.Rating).Average()) ?? 0.0)
                + (RatingPriorWeight
                    / ((product.RatingCount > 0 ? product.RatingCount : product.Ratings.Count) + RatingPriorWeight))
                * RatingPriorMean)
                .ThenByDescending(product => product.RatingCount > 0 ? product.RatingCount : product.Ratings.Count)
                .ThenBy(product => product.ProductId);
        }

        return baseQuery.Select(product => new ProductListItemDto
        {
            ProductId = product.ProductId,
            SellerId = product.SellerId,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Currency = product.Currency,
            StockQuantity = product.StockQuantity,
            MainImageUrl = product.Images
                .OrderBy(image => image.DisplayOrder)
                .Select(image => image.Url)
                .FirstOrDefault(),
            Tags = product.Categories
                .OrderBy(category => category.Name)
                .Select(category => new CategoryDto
                {
                    CategoryId = category.CategoryId,
                    Name = category.Name
                })
                .ToList(),
            AverageRating = (product.RatingCount > 0
                ? product.RatingAverage
                : product.Ratings.Select(rating => (double?)rating.Rating).Average()) ?? 0,
            RatingCount = product.RatingCount > 0
                ? product.RatingCount
                : product.Ratings.Count,
            Rating = new RatingSummaryDto(
                (product.RatingCount > 0 ? product.RatingCount : product.Ratings.Count) == 0
                    ? null
                    : Math.Round(
                        (product.RatingCount > 0
                            ? product.RatingAverage
                            : product.Ratings.Select(rating => (double?)rating.Rating).Average()) ?? 0,
                        2),
                product.RatingCount > 0
                    ? product.RatingCount
                    : product.Ratings.Count)
        });
    }

    public async Task<ProductDetailsDto?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
        {
            return null;
        }

        var product = await _productRepository.GetDetailsAsync(
            productId,
            cancellationToken);

        if (product is null
            || product.Status != ProductStatus.Published
            || product.Seller.Status != SellerStatus.Approved)
        {
            return null;
        }

        var ratingCount = product.RatingCount > 0
            ? product.RatingCount
            : product.Ratings.Count;
        var averageRating = ratingCount == 0
            ? (double?)null
            : Math.Round(
                product.RatingCount > 0
                    ? (product.RatingAverage ?? 0)
                    : product.Ratings.Average(rating => rating.Rating),
                2);
        var sellerCount = product.Seller.RatingCount;
        var sellerAvg = sellerCount == 0 ? null : product.Seller.RatingAverage;

        return new ProductDetailsDto
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Currency = product.Currency,
            StockQuantity = product.StockQuantity,
            Seller = new SellerSummaryDto
            {
                SellerId = product.SellerId,
                DisplayName = product.Seller.User.DisplayName,
                Rating = new RatingSummaryDto(sellerAvg, sellerCount)
            },
            Categories = product.Categories
                .OrderBy(category => category.Name)
                .Select(category => new CategoryDto
                {
                    CategoryId = category.CategoryId,
                    Name = category.Name
                })
                .ToList(),
            Images = product.Images
                .OrderBy(image => image.DisplayOrder)
                .Select(image => new ProductImageDto
                {
                    ProductImageId = image.ProductImageId,
                    Url = image.Url,
                    DisplayOrder = image.DisplayOrder
                })
                .ToList(),
            AverageRating = averageRating ?? 0,
            RatingCount = ratingCount,
            Rating = new RatingSummaryDto(averageRating, ratingCount),
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt ?? product.CreatedAt
        };
    }

    public async Task<IQueryable<SellerProductListItemDto>> GetSellerProductsAsync(
        CancellationToken cancellationToken = default)
    {
        var seller = await ResolveSellerAsync(cancellationToken);
        var products = _productRepository.GetBySeller(seller.SellerId);

        return products.Select(product => new SellerProductListItemDto
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Price = product.Price,
            Currency = product.Currency,
            StockQuantity = product.StockQuantity,
            Status = product.Status.ToString().ToLower(),
            MainImageUrl = product.Images.OrderBy(i => i.DisplayOrder).Select(i => i.Url).FirstOrDefault(),
            Categories = product.Categories
                .OrderBy(category => category.Name)
                .Select(category => new CategoryDto
                {
                    CategoryId = category.CategoryId,
                    Name = category.Name
                })
                .ToList(),
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt ?? product.CreatedAt
        });
    }

    public async Task<ProductStatusResponseDto> CreateAsync(
        PublishProductRequestDto request, CancellationToken cancellationToken = default)
    {
        var seller = await ResolveSellerAsync(cancellationToken);

        var product = new Product
        {
            Name = string.Empty,
            Status = ProductStatus.Draft,              // todo producto nace en borrador
            CreatedAt = DateTime.UtcNow,
            SellerId = seller.SellerId,
            Seller = seller,
            Ratings = new List<ProductRating>(),
            Categories = new List<Category>(),
            Images = new List<ProductImage>()
        };

        await ApplyChangesAsync(product, request, cancellationToken);

        try
        {
            ProductValidator.ValidateForPublish(product);
            product.Status = ProductStatus.Published;
        }
        catch (IncompleteProductException)
        {
            ProductValidator.ValidateForDraft(product);
            product.Status = ProductStatus.Draft;
        }

        await _productRepository.CreateProductAsync(product, cancellationToken);
        await _productRepository.SaveChangesAsync(cancellationToken);

        return new ProductStatusResponseDto(product.ProductId, ProductLifecycle.ToApiName(product.Status));
    }

    private async Task<SellerProfile> ResolveSellerAsync(CancellationToken cancellationToken)
    {
        var seller = await _productRepository.GetApprovedSellerAsync(
            _currentSeller.GetSellerId(),
            cancellationToken);

        return seller ?? throw new SellerUnavailableException();
    }

    private async Task ApplyChangesAsync(
    Product product, PublishProductRequestDto request, CancellationToken ct)
    {
        ValidateLegacyCurrency(request.AdditionalProperties);

        if (request.Name is not null)
            product.Name = request.Name.Trim();

        if (request.Description is not null)
            product.Description = request.Description.Trim();

        if (request.Price.HasValue)
            product.Price = request.Price.Value;

        if (request.StockQuantity.HasValue)
            product.StockQuantity = request.StockQuantity.Value;

        if (request.CategoryIds is not null)
        {
            var categories = await _productRepository.GetOrCreateCategoriesAsync(
                request.CategoryIds,
                categoryNames: null,
                ct);

            product.Categories.Clear();
            foreach (var category in categories)
                product.Categories.Add(category);
        }

        if (request.Images is not null)
        {
            if (request.Images.Count > 5)
            {
                throw new IncompleteProductException(new[]
                {
                    new ValidationErrorDetailDto("images", "A maximum of 5 product images are allowed.")
                });
            }

            var images = request.Images
                .Where(i => !string.IsNullOrWhiteSpace(i.Url))
                .OrderBy(i => i.DisplayOrder)
                .ToList();

            if (images.Select(i => i.DisplayOrder).Distinct().Count() != images.Count)
            {
                throw new IncompleteProductException(new[]
                {
                    new ValidationErrorDetailDto("images", "Image displayOrder values must be unique.")
                });
            }

            var orders = images.Select(i => i.DisplayOrder).ToHashSet();
            foreach (var existing in product.Images.Where(i => !orders.Contains(i.DisplayOrder)).ToList())
                product.Images.Remove(existing);

            foreach (var image in images)
            {
                var existing = product.Images.FirstOrDefault(i => i.DisplayOrder == image.DisplayOrder);
                if (existing is not null)
                    existing.Url = image.Url!.Trim();
                else
                    product.Images.Add(new ProductImage
                    {
                        Url = image.Url!.Trim(),
                        DisplayOrder = image.DisplayOrder
                    });
            }
        }
    }

    public async Task<ProductUpdateResponseDto> UpdateProductInfoAsync(
        int productId,
        UpdateProductInfoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var seller = await ResolveSellerAsync(cancellationToken);
        var product = await _productRepository.GetByIdDetailsSellerAsync(
            productId,
            cancellationToken);

        if (product is null || product.SellerId != seller.SellerId)
        {
            throw new SellerUnavailableException(
                "PRODUCT_NOT_FOUND",
                "Product not found or does not belong to this seller.");
        }

        var dto = new PublishProductRequestDto
        {
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            AdditionalProperties = request.AdditionalProperties,
            StockQuantity = request.StockQuantity,
            CategoryIds = request.CategoryIds,
            Images = request.Images
        };

        await ApplyChangesAsync(product, dto, cancellationToken);
        ProductValidator.ValidateForUpdate(product, request.Price.HasValue);

        try
        {
            ProductValidator.ValidateForPublish(product);
            if (product.Status == ProductStatus.Draft)
            {
                product.Status = ProductStatus.Published;
            }
        }
        catch (IncompleteProductException)
        {
            product.Status = ProductStatus.Draft;
        }

        product.UpdatedAt = DateTime.UtcNow;
        await _productRepository.SaveChangesAsync(cancellationToken);

        return new ProductUpdateResponseDto
        {
            ProductId = product.ProductId,
            Message = $"Product updated successfully. Status: {ProductLifecycle.ToApiName(product.Status)}",
            UpdatedAt = product.UpdatedAt.Value
        };
    }

    private static void ValidateLegacyCurrency(IDictionary<string, JsonElement>? properties)
    {
        if (properties is null)
        {
            return;
        }

        foreach (var (name, value) in properties)
        {
            if (name.Equals("currency", StringComparison.OrdinalIgnoreCase)
                && value.ValueKind != JsonValueKind.Null
                && (value.ValueKind != JsonValueKind.String
                    || !string.Equals(value.GetString()?.Trim(), "USD", StringComparison.OrdinalIgnoreCase)))
            {
                throw new IncompleteProductException(
                    [new ValidationErrorDetailDto("currency", "Product prices must be in USD.")]);
            }
        }
    }

    public async Task<ProductUpdateResponseDto> UpdateProductStatusAsync(
        int productId,
        UpdateProductStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!ProductStatusParser.TryParse(request.Status, out var newStatus))
        {
            throw new ProductStatusConflictException(
                "INVALID_STATUS",
                "Status must be one of: draft, published, withdrawn, archived.");
        }

        var seller = await ResolveSellerAsync(cancellationToken);
        var product = await _productRepository.GetByIdDetailsSellerAsync(
            productId,
            cancellationToken);

        if (product is null || product.SellerId != seller.SellerId)
        {
            throw new SellerUnavailableException(
                "PRODUCT_NOT_FOUND",
                "Product not found or does not belong to this seller.");
        }

        if (product.Status == newStatus)
        {
            return new ProductUpdateResponseDto
            {
                ProductId = product.ProductId,
                Message = $"Product status is already {ProductLifecycle.ToApiName(newStatus)}.",
                UpdatedAt = product.UpdatedAt ?? product.CreatedAt
            };
        }

        ProductValidator.ValidatePublishedStatusTransition(product.Status, newStatus);

        if (newStatus == ProductStatus.Published)
        {
            ProductValidator.ValidateForPublish(product);
            product.Status = ProductStatus.Published;
        }
        else if (newStatus == ProductStatus.Draft)
        {
            ProductValidator.ValidateForDraft(product);
            product.Status = ProductStatus.Draft;
        }
        else if (ProductLifecycle.CanTransition(product.Status, newStatus))
        {
            product.Status = newStatus;
        }
        else
        {
            throw new ProductStatusConflictException(
                "INVALID_TRANSITION",
                $"Cannot transition from {ProductLifecycle.ToApiName(product.Status)} to {ProductLifecycle.ToApiName(newStatus)}.");
        }

        product.UpdatedAt = DateTime.UtcNow;
        await _productRepository.SaveChangesAsync(cancellationToken);

        return new ProductUpdateResponseDto
        {
            ProductId = product.ProductId,
            Message = $"Product status updated to {ProductLifecycle.ToApiName(product.Status)}.",
            UpdatedAt = product.UpdatedAt.Value
        };
    }

    public async Task<ProductStockResponseDto> AdjustStockAsync(
        int productId,
        int adjustment,
        CancellationToken cancellationToken = default)
    {
        if (_db is null)
        {
            throw new InvalidOperationException(
                "Atomic stock adjustment requires ApplicationDbContext.");
        }

        var seller = await ResolveSellerAsync(cancellationToken);
        var existing = await _db.Products
            .AsNoTracking()
            .Where(p => p.ProductId == productId && p.SellerId == seller.SellerId)
            .Select(p => new { p.ProductId, p.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is null)
        {
            throw new SellerUnavailableException(
                "PRODUCT_NOT_FOUND",
                "Product not found or does not belong to this seller.");
        }

        var now = DateTime.UtcNow;
        if (_db.Database.IsRelational())
        {
            var affected = await _db.Products
                .Where(p => p.ProductId == productId
                    && p.SellerId == seller.SellerId
                    && p.StockQuantity + adjustment >= 0)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.StockQuantity, p => p.StockQuantity + adjustment)
                    .SetProperty(p => p.Status, p => p.StockQuantity + adjustment == 0
                        ? ProductStatus.OutOfStock
                        : p.Status)
                    .SetProperty(p => p.UpdatedAt, now),
                    cancellationToken);

            if (affected == 0)
            {
                throw new ProductStatusConflictException(
                    "INSUFFICIENT_STOCK",
                    "Stock adjustment cannot drop quantity below 0.");
            }
        }
        else
        {
            var tracked = await _db.Products
                .FirstAsync(p => p.ProductId == productId && p.SellerId == seller.SellerId,
                    cancellationToken);

            if (tracked.StockQuantity + adjustment < 0)
            {
                throw new ProductStatusConflictException(
                    "INSUFFICIENT_STOCK",
                    "Stock adjustment cannot drop quantity below 0.");
            }

            tracked.StockQuantity += adjustment;
            if (tracked.StockQuantity == 0)
            {
                tracked.Status = ProductStatus.OutOfStock;
            }
            tracked.UpdatedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        var updated = await _db.Products
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .Select(p => new { p.StockQuantity, p.Status })
            .FirstAsync(cancellationToken);

        if (_stockNotifier is not null)
        {
            await _stockNotifier.NotifyStockUpdatedAsync(
                productId,
                updated.StockQuantity,
                updated.Status,
                cancellationToken);
        }

        var apiStatus = updated.Status == ProductStatus.OutOfStock
            ? "out-of-stock"
            : updated.Status.ToString().ToLowerInvariant();

        return new ProductStockResponseDto(productId, updated.StockQuantity, apiStatus);
    }

}
