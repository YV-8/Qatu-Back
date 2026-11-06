using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Bussiness.Validators;

namespace qatu_Backend.Bussiness.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICurrentSellerProvider _currentSeller;

    public ProductService(IProductRepository productRepository, ICurrentSellerProvider currentSeller)
    {
        _productRepository = productRepository;
        _currentSeller = currentSeller;
    }

    public IQueryable<ProductListItemDto> GetPublishedProducts() =>
        _productRepository.GetPublishedProducts()
            .Select(product => new ProductListItemDto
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
                    .Select(category => new CategoryDto
                    {
                        CategoryId = category.CategoryId,
                        Name = category.Name
                    })
                    .ToList(),
                AverageRating = product.Ratings
                    .Select(rating => (double?)rating.Rating)
                    .Average() ?? 0,
                RatingCount = product.Ratings.Count
            });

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
            UpdatedAt = product.UpdatedAt ?? product.CreatedAt
        };
    }

    public async Task<IReadOnlyCollection<SellerProductListItemDto>> GetSellerProductsAsync(
        ProductStatus? status, CancellationToken cancellationToken = default)
    {
        var seller = await ResolveSellerAsync(cancellationToken);
        var products = await _productRepository.GetBySellerAsync(seller.SellerId, status, cancellationToken);

        return products.Select(product => new SellerProductListItemDto
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            Status = ProductLifecycle.ToApiName(product.Status),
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
        }).ToList();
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

}