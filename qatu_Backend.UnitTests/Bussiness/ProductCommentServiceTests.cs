using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductCommentServiceTests
{
    [Fact]
    public async Task CreateAsync_PurchasedPublishedProduct_SavesSanitizedCommentAndRating()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        var result = await service.CreateAsync(
            product.ProductId,
            buyer.UserId,
            buyer.DisplayName,
            new CreateProductCommentRequestDto(
                "  <script>alert('xss')</script><b>Excelente</b> producto &amp; envío rápido!  ",
                4));

        Assert.Equal(product.ProductId, result.ProductId);
        Assert.Equal(buyer.UserId, result.Author.Id);
        Assert.Equal(buyer.DisplayName, result.Author.Name);
        Assert.Equal("Excelente producto & envío rápido!", result.Body);
        Assert.Equal(4, result.Rating);

        var saved = await db.ProductRatings.SingleAsync();
        Assert.Equal("Excelente producto & envío rápido!", saved.Comment);
        Assert.Equal(4, saved.Rating);

        var updatedProduct = await db.Products.SingleAsync(p => p.ProductId == product.ProductId);
        Assert.Equal(4.0, updatedProduct.RatingAverage);
        Assert.Equal(1, updatedProduct.RatingCount);

        var updatedSeller = await db.SellerProfiles.SingleAsync(s => s.SellerId == product.SellerId);
        Assert.Equal(4.0, updatedSeller.RatingAverage);
        Assert.Equal(1, updatedSeller.RatingCount);
    }

    [Fact]
    public async Task CreateAsync_WithoutRating_DefaultsToFive()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        var result = await service.CreateAsync(
            product.ProductId,
            buyer.UserId,
            buyer.DisplayName,
            new CreateProductCommentRequestDto("Muy buena calidad."));

        Assert.Equal(5, result.Rating);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t\n  ")]
    [InlineData("<script>alert(1)</script>   ")]
    public async Task CreateAsync_EmptyOrWhitespaceBody_Throws422(string? body)
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto(body, 5)));

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("COMMENT_EMPTY", ex.Code);
    }

    [Fact]
    public async Task CreateAsync_Exceeding500Characters_Throws422()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        var longBody = new string('a', 501);

        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto(longBody, 5)));

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("COMMENT_TOO_LONG", ex.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task CreateAsync_InvalidRating_Throws422(int invalidRating)
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto("Buen producto", invalidRating)));

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("INVALID_RATING", ex.Code);
    }

    [Fact]
    public async Task CreateAsync_UnpublishedProduct_Throws404()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Draft);

        var service = new ProductCommentService(db);
        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto("Buen producto", 5)));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("PRODUCT_NOT_FOUND", ex.Code);
    }

    [Fact]
    public async Task CreateAsync_BuyerHasNotPurchasedProduct_Throws403()
    {
        await using var db = CreateDatabase();
        var (_, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var otherBuyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Otro Comprador",
            Role = UserRole.Buyer
        };
        db.Users.Add(otherBuyer);
        await db.SaveChangesAsync();

        var service = new ProductCommentService(db);
        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                otherBuyer.UserId,
                otherBuyer.DisplayName,
                new CreateProductCommentRequestDto("No lo compré", 5)));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal("PURCHASE_REQUIRED", ex.Code);
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task CreateAsync_UnpaidOrder_DoesNotAllowComment(OrderStatus status)
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);
        var order = await db.Orders.SingleAsync();
        order.Status = status;
        await db.SaveChangesAsync();

        var service = new ProductCommentService(db);
        var exception = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto("Buen producto", 5)));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("PURCHASE_REQUIRED", exception.Code);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCommentBySameBuyer_Throws409()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var service = new ProductCommentService(db);
        await service.CreateAsync(
            product.ProductId,
            buyer.UserId,
            buyer.DisplayName,
            new CreateProductCommentRequestDto("Primer comentario", 5));

        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.CreateAsync(
                product.ProductId,
                buyer.UserId,
                buyer.DisplayName,
                new CreateProductCommentRequestDto("Segundo comentario", 4)));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("COMMENT_ALREADY_EXISTS", ex.Code);
    }

    [Fact]
    public async Task GetByProductAsync_PublishedProduct_ReturnsOnlyNonEmptyComments()
    {
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        var secondBuyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Comprador 2",
            Role = UserRole.Buyer
        };
        db.Users.Add(secondBuyer);
        db.ProductRatings.AddRange(
            new ProductRating
            {
                ProductId = product.ProductId,
                UserId = buyer.UserId,
                Rating = 5,
                Comment = null,
                CreatedAt = DateTime.UtcNow.AddMinutes(-10)
            },
            new ProductRating
            {
                ProductId = product.ProductId,
                UserId = secondBuyer.UserId,
                Rating = 4,
                Comment = "Muy buen producto",
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var results = await new ProductCommentService(db).GetByProductAsync(product.ProductId);

        var item = Assert.Single(results.Data);
        Assert.Equal(secondBuyer.UserId, item.Author.Id);
        Assert.Equal("Comprador 2", item.Author.Name);
        Assert.Equal("Muy buen producto", item.Body);
        Assert.Equal(4, item.Rating);
    }

    [Fact]
    public async Task GetByProductAsync_UnpublishedProduct_Throws404()
    {
        await using var db = CreateDatabase();
        var (_, _, product) = await SeedPurchaseAsync(db, ProductStatus.Draft);

        var ex = await Assert.ThrowsAsync<ProductCommentException>(() =>
            new ProductCommentService(db).GetByProductAsync(product.ProductId));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("PRODUCT_NOT_FOUND", ex.Code);
    }

    [Fact]
    public async Task GetByProductAsync_PagesNewestFirst_WithStableOrderAndFilteredTotal()
    {
        // Arrange
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        db.ProductRatings.AddRange(
            new ProductRating { ProductRatingId = 30, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 5, Comment = "Newest", CreatedAt = start.AddDays(1) },
            new ProductRating { ProductRatingId = 20, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 4, Comment = "Same time, higher ID", CreatedAt = start },
            new ProductRating { ProductRatingId = 10, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 3, Comment = "Oldest", CreatedAt = start },
            new ProductRating { ProductRatingId = 40, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 5, Comment = null, CreatedAt = start },
            new ProductRating { ProductRatingId = 50, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 5, Comment = "", CreatedAt = start },
            new ProductRating { ProductRatingId = 60, ProductId = product.ProductId, UserId = buyer.UserId,
                Rating = 5, Comment = "   ", CreatedAt = start });
        var (_, _, otherProduct) = await SeedPurchaseAsync(db, ProductStatus.Published);
        db.ProductRatings.Add(new ProductRating { ProductId = otherProduct.ProductId, UserId = buyer.UserId,
            Rating = 5, Comment = "Other product", CreatedAt = start });
        await db.SaveChangesAsync();
        var service = new ProductCommentService(db);

        // Act
        var first = await service.GetByProductAsync(product.ProductId, page: 1, limit: 2);
        var second = await service.GetByProductAsync(product.ProductId, page: 2, limit: 2);
        var beyond = await service.GetByProductAsync(product.ProductId, page: int.MaxValue, limit: 100);

        // Assert
        Assert.Equal(new[] { 30, 20 }, first.Data.Select(comment => comment.Id));
        Assert.Equal(10, Assert.Single(second.Data).Id);
        Assert.Equal(1, first.Page);
        Assert.Equal(2, second.Page);
        Assert.Equal(2, first.Limit);
        Assert.Equal(2, second.Limit);
        Assert.Equal(3, first.Total);
        Assert.Equal(3, second.Total);
        Assert.Empty(beyond.Data);
        Assert.Equal(3, beyond.Total);
    }

    [Fact]
    public async Task GetByProductAsync_DefaultsToTwenty_AndExcludesPhysicallyDeletedRows()
    {
        // Arrange
        await using var db = CreateDatabase();
        var (buyer, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);
        var start = DateTime.UtcNow;
        var ratings = Enumerable.Range(1, 22).Select(index => new ProductRating
        {
            ProductId = product.ProductId,
            UserId = buyer.UserId,
            Rating = 5,
            Comment = $"Comment {index}",
            CreatedAt = start.AddMinutes(index)
        }).ToList();
        db.ProductRatings.AddRange(ratings);
        await db.SaveChangesAsync();
        db.ProductRatings.Remove(ratings[0]);
        await db.SaveChangesAsync();

        // Act
        var result = await new ProductCommentService(db).GetByProductAsync(product.ProductId);

        // Assert
        Assert.Equal(1, result.Page);
        Assert.Equal(20, result.Limit);
        Assert.Equal(21, result.Total);
        Assert.Equal(20, result.Data.Count);
        Assert.Equal("Comment 22", result.Data[0].Body);
        Assert.Equal("Comment 3", result.Data[^1].Body);
        Assert.DoesNotContain(result.Data, comment => comment.Id == ratings[0].ProductRatingId);
    }

    [Fact]
    public async Task GetByProductAsync_NoComments_ReturnsEmptyPage()
    {
        // Arrange
        await using var db = CreateDatabase();
        var (_, _, product) = await SeedPurchaseAsync(db, ProductStatus.Published);

        // Act
        var result = await new ProductCommentService(db).GetByProductAsync(product.ProductId);

        // Assert
        Assert.Empty(result.Data);
        Assert.Equal(0, result.Total);
        Assert.Equal(1, result.Page);
        Assert.Equal(20, result.Limit);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 101)]
    public async Task GetByProductAsync_InvalidPagination_Throws400(int page, int limit)
    {
        // Arrange
        await using var db = CreateDatabase();
        var service = new ProductCommentService(db);

        // Act
        var error = await Assert.ThrowsAsync<ProductCommentException>(() =>
            service.GetByProductAsync(1, page, limit));

        // Assert
        Assert.Equal(400, error.StatusCode);
        Assert.Equal("INVALID_PAGINATION", error.Code);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private static async Task<(User Buyer, User Seller, Product Product)> SeedPurchaseAsync(
        ApplicationDbContext db,
        ProductStatus status)
    {
        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Marce",
            Role = UserRole.Buyer
        };

        var sellerUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Tienda Qatu",
            Role = UserRole.Seller
        };

        var sellerProfile = new SellerProfile
        {
            UserId = sellerUser.UserId,
            PhoneNumber = "+591 70000001",
            User = sellerUser
        };

        var product = new Product
        {
            Name = "Poncho Andino",
            Description = "Hecho a mano",
            Price = 150m,
            StockQuantity = 5,
            SellerId = sellerUser.UserId,
            Seller = sellerProfile,
            Status = status
        };

        db.Users.AddRange(buyer, sellerUser);
        db.SellerProfiles.Add(sellerProfile);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var order = new Order
        {
            BuyerId = buyer.UserId,
            Status = OrderStatus.Paid,
            TotalAmount = 150m,
            Items =
            [
                new OrderItem
                {
                    ProductId = product.ProductId,
                    SellerId = sellerUser.UserId,
                    Quantity = 1,
                    UnitPrice = 150m
                }
            ]
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return (buyer, sellerUser, product);
    }
}
