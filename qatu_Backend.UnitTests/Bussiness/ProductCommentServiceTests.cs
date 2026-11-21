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
    public async Task GetByProductAsync_PublishedProduct_ReturnsOnlyNonEmptyCommentsNewestFirst()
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

        var item = Assert.Single(results);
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
