using System.Text.Json;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;

    public ProductService(IProductRepository productRepository)
    {
        _productRepository = productRepository;
    }

    public async Task<PagedResultDto<ProductListItemDto>> GetPagedAsync(
        ProductListRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.MinPrice.HasValue
            && request.MaxPrice.HasValue
            && request.MinPrice > request.MaxPrice)
        {
            throw new ProductFilterException(
                "INVALID_PRICE_RANGE",
                "minPrice must be less than or equal to maxPrice.");
        }

        if (request.CategoryId.HasValue
            && !await _productRepository.CategoryExistsAsync(
                request.CategoryId.Value,
                cancellationToken))
        {
            throw new ProductFilterException(
                "UNKNOWN_CATEGORY",
                "The specified category does not exist.");
        }

        if (!ProductSortParser.TryParse(request.Sort, out var sort))
        {
            throw new ProductFilterException(
                "INVALID_SORT",
                "Sort must be one of: newest, price_asc, price_desc, rating_desc, name_asc, name_desc.");
        }

        var searchTerm = string.IsNullOrWhiteSpace(request.Query)
            ? null
            : request.Query.Trim();

        if (searchTerm is { Length: < 2 })
        {
            throw new ProductFilterException(
                "QUERY_TOO_SHORT",
                "Query must have at least 2 characters.");
        }

        if (searchTerm is { Length: > 100 })
        {
            throw new ProductFilterException(
                "QUERY_TOO_LONG",
                "Query must have at most 100 characters.");
        }

        var (items, totalCount) = await _productRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.CategoryId,
            searchTerm,
            ProductStatus.Published,
            request.MinPrice,
            request.MaxPrice,
            request.SellerId,
            sort,
            cancellationToken);

        return new PagedResultDto<ProductListItemDto>
        {
            Items = items.Select(item => new ProductListItemDto
            {
                ProductId = item.ProductId,
                Name = item.Name,
                Description = item.Description,
                Price = item.Price,
                StockQuantity = item.StockQuantity,
                MainImageUrl = item.MainImageUrl,
                Tags = item.Tags
                    .Select(tag => new CategoryDto
                    {
                        CategoryId = tag.CategoryId,
                        Name = tag.Name
                    })
                    .ToList(),
                AverageRating = Math.Round(item.AverageRating, 2),
                RatingCount = item.RatingCount
            }).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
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

        var ratingCount = product.Ratings.Count;
        var averageRating = ratingCount == 0
            ? 0
            : product.Ratings.Average(rating => rating.Rating);

        return new ProductDetailsDto
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            AdditionalInfo = ParseAdditionalInfo(product.AdditionalInfoJson),
            Seller = new SellerSummaryDto
            {
                SellerId = product.SellerId,
                DisplayName = product.Seller.User.DisplayName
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
            AverageRating = Math.Round(averageRating, 2),
            RatingCount = ratingCount,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt
        };
    }

    private static JsonElement ParseAdditionalInfo(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}