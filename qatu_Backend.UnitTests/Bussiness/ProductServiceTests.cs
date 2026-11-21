using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductServiceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetDetailsAsync_WithInvalidId_ReturnsNullWithoutCallingRepository(
        int productId)
    {
        var repository = new FakeProductRepository();
        var service = CreateService(repository);

        var result = await service.GetDetailsAsync(productId);

        Assert.Null(result);
        Assert.Equal(0, repository.GetDetailsCallCount);
    }

    [Fact]
    public async Task GetDetailsAsync_WhenProductDoesNotExist_ReturnsNull()
    {
        var repository = new FakeProductRepository
        {
            ProductDetails = null
        };
        var service = CreateService(repository);

        var result = await service.GetDetailsAsync(99);

        Assert.Null(result);
        Assert.Equal(1, repository.GetDetailsCallCount);
    }

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Archived)]
    public async Task GetDetailsAsync_WhenProductIsNotPublished_ReturnsNull(
        ProductStatus status)
    {
        var repository = new FakeProductRepository
        {
            ProductDetails = CreateProduct(status)
        };
        var service = CreateService(repository);

        var result = await service.GetDetailsAsync(10);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(SellerStatus.Suspended)]
    [InlineData(SellerStatus.Pending)]
    [InlineData(SellerStatus.Rejected)]
    public async Task GetDetailsAsync_WhenSellerIsNotApproved_ReturnsNull(
        SellerStatus sellerStatus)
    {
        var repository = new FakeProductRepository
        {
            ProductDetails = CreateProduct(ProductStatus.Published, sellerStatus)
        };
        var service = CreateService(repository);

        var result = await service.GetDetailsAsync(10);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetDetailsAsync_WhenPublished_MapsCompleteProductDetails()
    {
        var product = CreateProduct(ProductStatus.Published);
        product.Categories.Add(new Category { CategoryId = 2, Name = "Textiles" });
        product.Categories.Add(new Category { CategoryId = 1, Name = "Artesanías" });
        product.Images.Add(new ProductImage
        {
            ProductImageId = Guid.NewGuid(),
            Url = "second.jpg",
            DisplayOrder = 2
        });
        product.Images.Add(new ProductImage
        {
            ProductImageId = Guid.NewGuid(),
            Url = "first.jpg",
            DisplayOrder = 1
        });
        product.Ratings.Add(new ProductRating { Rating = 4 });
        product.Ratings.Add(new ProductRating { Rating = 5 });

        var repository = new FakeProductRepository
        {
            ProductDetails = product
        };
        var service = CreateService(repository);

        var result = await service.GetDetailsAsync(product.ProductId);

        Assert.NotNull(result);
        Assert.Equal("Vendedora Qatu", result.Seller.DisplayName);
        Assert.Equal(4.5, result.AverageRating);
        Assert.Equal(2, result.RatingCount);
        Assert.Equal(new[] { "Artesanías", "Textiles" },
            result.Categories.Select(category => category.Name));
        Assert.Equal(new[] { "first.jpg", "second.jpg" },
            result.Images.Select(image => image.Url));
    }

    private static ProductService CreateService(FakeProductRepository repository) =>
        new(repository, new FakeCurrentSellerProvider(repository.DefaultApprovedSeller!.SellerId));

    private static ProductService CreateService() => CreateService(new FakeProductRepository());

    private sealed class FakeCurrentSellerProvider(Guid sellerId) : ICurrentSellerProvider
    {
        public Guid GetSellerId() => sellerId;
    }

    private static Product CreateProduct(
        ProductStatus status,
        SellerStatus sellerStatus = SellerStatus.Approved)
    {
        var sellerId = Guid.NewGuid();

        return new Product
        {
            ProductId = 10,
            Name = "Producto de prueba",
            Description = "Descripción de prueba",
            Price = 50m,
            StockQuantity = 5,
            SellerId = sellerId,
            Seller = new SellerProfile
            {
                SellerId = sellerId,
                UserId = Guid.NewGuid(),
                Status = sellerStatus,
                User = new User
                {
                    ExternalIdentityId = "iam-test-user",
                    DisplayName = "Vendedora Qatu"
                }
            },
            Status = status,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
    }

    private sealed class FakeProductRepository : IProductRepository
    {
        public Product? ProductDetails { get; init; }
        public int GetDetailsCallCount { get; private set; }

        public IQueryable<Product> GetPublishedProducts() =>
            throw new NotSupportedException();

        public Task<Product?> GetDetailsAsync(
            int productId,
            CancellationToken cancellationToken = default)
        {
            GetDetailsCallCount++;
            return Task.FromResult(ProductDetails);
        }

        public Task<Product?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ExistsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product> AddAsync(
            Product entity,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task Update(Product entity) =>
            throw new NotSupportedException();

        public Task Remove(Product entity) =>
            throw new NotSupportedException();

        public IReadOnlyCollection<Product> SellerProducts { get; set; } = Array.Empty<Product>();

        public IQueryable<Product> GetBySeller(Guid sellerId) =>
            SellerProducts.AsQueryable()
                .Where(product => product.SellerId == sellerId);

        public Task<SellerDashboardSnapshot?> GetDashboardByUserAsync(
            string externalIdentityId,
            int lowStockThreshold,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Product? ProductForSeller { get; set; }
        public int SaveChangesCallCount { get; private set; }

        public Task<Product?> GetByIdDetailsSellerAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ProductForSeller);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.CompletedTask;
        }

        public SellerProfile? DefaultApprovedSeller { get; set; } = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Status = SellerStatus.Approved,
            User = new User { UserId = Guid.NewGuid(), DisplayName = "Vendedor Test", ExternalIdentityId = "ext_1" }
        };

        public Task<IReadOnlyCollection<Category>> GetOrCreateCategoriesAsync(
            IReadOnlyCollection<int>? categoryIds,
            IReadOnlyCollection<string>? categoryNames,
            CancellationToken cancellationToken = default)
        {
            var list = new List<Category>();
            if (categoryIds is not null)
            {
                foreach (var id in categoryIds)
                {
                    list.Add(new Category { CategoryId = id, Name = $"Cat_{id}" });
                }
            }
            if (categoryNames is not null)
            {
                int nextId = 100;
                foreach (var name in categoryNames)
                {
                    list.Add(new Category { CategoryId = nextId++, Name = name });
                }
            }
            return Task.FromResult<IReadOnlyCollection<Category>>(list);
        }

        public Task<SellerProfile?> GetDefaultApprovedSellerAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(DefaultApprovedSeller);

        public Task<SellerProfile?> GetApprovedSellerAsync(
            Guid sellerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(DefaultApprovedSeller?.SellerId == sellerId
                ? DefaultApprovedSeller
                : null);

        public Task<Product> CreateProductAsync(
            Product product,
            CancellationToken cancellationToken = default)
        {
            product.ProductId = 123;
            ProductForSeller = product;
            return Task.FromResult(product);
        }
    }

    [Fact]
    public async Task CreateAsync_WhenComplete_PublishesAndSavesCategoriesAndImageOrder()
    {
        var repository = new FakeProductRepository();
        var service = CreateService(repository);
        var request = new PublishProductRequestDto
        {
            Name = "Poncho Andino",
            Description = "Tejido de alpaca",
            Price = 250m,
            StockQuantity = 15,
            CategoryIds = new[] { 2, 3 },
            Images = new[]
            {
                new ProductImageInputDto { Url = "https://example.com/poncho-2.jpg", DisplayOrder = 2 },
                new ProductImageInputDto { Url = "https://example.com/poncho-1.jpg", DisplayOrder = 1 }
            }
        };

        var result = await service.CreateAsync(request);

        Assert.Equal("published", result.Status);
        Assert.Equal(1, repository.SaveChangesCallCount);
        Assert.NotNull(repository.ProductForSeller);
        Assert.Equal(ProductStatus.Published, repository.ProductForSeller.Status);
        Assert.Equal(new[] { 2, 3 }, repository.ProductForSeller.Categories.Select(category => category.CategoryId));
        Assert.Equal(
            new[] { (1, "https://example.com/poncho-1.jpg"), (2, "https://example.com/poncho-2.jpg") },
            repository.ProductForSeller.Images.Select(image => (image.DisplayOrder, image.Url)));
    }

    [Fact]
    public async Task CreateAsync_WhenPublishFieldsAreMissing_CreatesDraft()
    {
        var repository = new FakeProductRepository();
        var service = CreateService(repository);

        var result = await service.CreateAsync(new PublishProductRequestDto
        {
            Name = "Tazón orgánico",
            StockQuantity = 10
        });

        Assert.Equal("draft", result.Status);
        Assert.Equal(ProductStatus.Draft, repository.ProductForSeller!.Status);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task CreateAsync_WhenDraftMinimumIsInvalid_DoesNotSaveProduct()
    {
        var repository = new FakeProductRepository();
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<IncompleteProductException>(() =>
            service.CreateAsync(new PublishProductRequestDto { Name = " " }));

        Assert.Contains(exception.Details, detail => detail.Field == "name");
        Assert.Null(repository.ProductForSeller);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Theory]
    [InlineData("\"EUR\"")]
    [InlineData("123")]
    public async Task CreateAsync_WhenLegacyCurrencyIsNotUsd_RejectsRequest(string currencyJson)
    {
        var repository = new FakeProductRepository();
        var service = CreateService(repository);
        var request = System.Text.Json.JsonSerializer.Deserialize<PublishProductRequestDto>(
            $$"""{"name":"Product","price":20,"currency":{{currencyJson}}}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        var exception = await Assert.ThrowsAsync<IncompleteProductException>(() => service.CreateAsync(request));

        Assert.Contains(exception.Details, detail => detail.Field == "currency");
        Assert.Null(repository.ProductForSeller);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductInfoAsync_WhenLegacyCurrencyIsNotUsd_DoesNotChangePrice()
    {
        var repository = new FakeProductRepository();
        var product = CreateProduct(ProductStatus.Published);
        product.SellerId = repository.DefaultApprovedSeller!.SellerId;
        product.Seller = repository.DefaultApprovedSeller;
        repository.ProductForSeller = product;
        var originalPrice = product.Price;
        var request = System.Text.Json.JsonSerializer.Deserialize<UpdateProductInfoRequestDto>(
            """{"price":99,"CURRENCY":"EUR"}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        var exception = await Assert.ThrowsAsync<IncompleteProductException>(() =>
            CreateService(repository).UpdateProductInfoAsync(product.ProductId, request));

        Assert.Contains(exception.Details, detail => detail.Field == "currency");
        Assert.Equal(originalPrice, product.Price);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductInfoAsync_WhenRequiredFieldsAreMissing_SavesAsDraft()
    {
        var repository = new FakeProductRepository();
        var product = CreateProduct(ProductStatus.Published);
        product.SellerId = repository.DefaultApprovedSeller!.SellerId;
        product.Seller = repository.DefaultApprovedSeller;
        product.Description = null;
        product.Images.Clear();
        product.Categories.Clear();
        repository.ProductForSeller = product;
        var service = CreateService(repository);

        var result = await service.UpdateProductInfoAsync(
            product.ProductId,
            new UpdateProductInfoRequestDto
            {
                Name = string.Empty,
                StockQuantity = 1,
                CategoryIds = Array.Empty<int>()
            });

        Assert.Equal("draft", ProductLifecycle.ToApiName(product.Status));
        Assert.Equal(product.ProductId, result.ProductId);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductInfoAsync_WhenStockIsZero_DoesNotSaveProduct()
    {
        var repository = new FakeProductRepository();
        var product = CreateProduct(ProductStatus.Published);
        product.SellerId = repository.DefaultApprovedSeller!.SellerId;
        product.Seller = repository.DefaultApprovedSeller;
        repository.ProductForSeller = product;
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<IncompleteProductException>(() =>
            service.UpdateProductInfoAsync(
                product.ProductId,
                new UpdateProductInfoRequestDto { StockQuantity = 0 }));

        Assert.Contains(exception.Details, detail => detail.Field == "stockQuantity");
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductInfoAsync_WhenMoreThanFiveImagesAreProvided_DoesNotSaveProduct()
    {
        var repository = new FakeProductRepository();
        var product = CreateProduct(ProductStatus.Published);
        product.SellerId = repository.DefaultApprovedSeller!.SellerId;
        product.Seller = repository.DefaultApprovedSeller;
        repository.ProductForSeller = product;
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<IncompleteProductException>(() =>
            service.UpdateProductInfoAsync(
                product.ProductId,
                new UpdateProductInfoRequestDto
                {
                    StockQuantity = 1,
                    Images = Enumerable.Range(1, 6)
                        .Select(order => new ProductImageInputDto
                        {
                            Url = $"https://example.com/image-{order}.jpg",
                            DisplayOrder = order
                        })
                        .ToArray()
                }));

        Assert.Contains(exception.Details, detail => detail.Field == "images");
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductInfoAsync_WhenProductBelongsToAnotherSeller_ThrowsProductNotFound()
    {
        var repository = new FakeProductRepository();
        var foreignProduct = CreateProduct(ProductStatus.Published);
        foreignProduct.SellerId = Guid.NewGuid();
        repository.ProductForSeller = foreignProduct;
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<SellerUnavailableException>(() =>
            service.UpdateProductInfoAsync(
                foreignProduct.ProductId,
                new UpdateProductInfoRequestDto
                {
                    Name = "Hijacked product",
                    StockQuantity = 1
                }));

        Assert.Equal("PRODUCT_NOT_FOUND", exception.Code);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task UpdateProductStatusAsync_WhenProductBelongsToAnotherSeller_ThrowsProductNotFound()
    {
        var repository = new FakeProductRepository();
        var foreignProduct = CreateProduct(ProductStatus.Published);
        foreignProduct.SellerId = Guid.NewGuid();
        repository.ProductForSeller = foreignProduct;
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<SellerUnavailableException>(() =>
            service.UpdateProductStatusAsync(
                foreignProduct.ProductId,
                new UpdateProductStatusRequestDto("archived")));

        Assert.Equal("PRODUCT_NOT_FOUND", exception.Code);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task GetSellerProductsAsync_MapsCategories()
    {
        var product = CreateProduct(ProductStatus.Draft);
        product.Categories.Add(new Category { CategoryId = 2, Name = "Textiles" });
        product.Categories.Add(new Category { CategoryId = 1, Name = "Artesanías" });
        var repository = new FakeProductRepository { SellerProducts = new[] { product } };
        product.SellerId = repository.DefaultApprovedSeller!.SellerId;
        var service = CreateService(repository);

        var result = await service.GetSellerProductsAsync();

        var item = Assert.Single(result);
        Assert.Equal(new[] { "Artesanías", "Textiles" }, item.Categories.Select(category => category.Name));
    }
}