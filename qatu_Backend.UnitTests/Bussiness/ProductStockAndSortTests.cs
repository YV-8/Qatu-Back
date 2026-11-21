using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductStockAndSortTests
{
    [Fact]
    public async Task AdjustStockAsync_DeltaUpdatesSetsOutOfStockAndNotifies()
    {
        await using var db = CreateDatabase();
        var (sellerUser, sellerProfile, product) = await SeedProductAsync(db, stock: 5);
        var notifier = new RecordingStockNotifier();
        var service = new ProductService(
            new ProductRepository(db),
            new StubSellerProvider(sellerUser.ExternalIdentityId, sellerProfile.SellerId),
            db,
            notifier);

        var increased = await service.AdjustStockAsync(product.ProductId, 3);
        Assert.Equal(8, increased.StockQuantity);
        Assert.Equal("published", increased.Status);

        var depleted = await service.AdjustStockAsync(product.ProductId, -8);
        Assert.Equal(0, depleted.StockQuantity);
        Assert.Equal("out-of-stock", depleted.Status);

        Assert.Equal(2, notifier.Events.Count);
        Assert.Equal((product.ProductId, 0, ProductStatus.OutOfStock), notifier.Events[1]);

        await Assert.ThrowsAsync<ProductStatusConflictException>(
            () => service.AdjustStockAsync(product.ProductId, -1));
    }

    [Fact]
    public async Task GetPublishedProducts_SortByRating_UsesWeightedCalculation()
    {
        await using var db = CreateDatabase();
        var (_, seller, _) = await SeedProductAsync(db, stock: 5, ratingAvg: 5.0, ratingCount: 1);
        db.Products.Add(new Product
        {
            Name = "Popular Top Rated",
            Price = 50m,
            StockQuantity = 10,
            SellerId = seller.SellerId,
            Status = ProductStatus.Published,
            RatingAverage = 4.9,
            RatingCount = 50
        });
        await db.SaveChangesAsync();

        var service = new ProductService(
            new ProductRepository(db),
            new StubSellerProvider("unused"));

        var results = await service.GetPublishedProducts("rating").ToListAsync();

        Assert.Equal(2, results.Count);
        Assert.Equal("Popular Top Rated", results[0].Name);
        Assert.Equal(4.9, results[0].Rating.Average);
        Assert.Equal(50, results[0].Rating.Count);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"stock-sort-{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<(User SellerUser, SellerProfile Seller, Product Product)> SeedProductAsync(
        ApplicationDbContext db,
        int stock,
        double? ratingAvg = null,
        int ratingCount = 0)
    {
        var sellerUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = $"seller-{Guid.NewGuid()}",
            DisplayName = "Seller",
            Role = UserRole.Seller
        };
        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = sellerUser.UserId,
            Title = "Seller Store",
            PhoneNumber = "+591 70000001",
            Status = SellerStatus.Approved,
            User = sellerUser
        };
        var product = new Product
        {
            Name = "Single Vote Product",
            Price = 20m,
            StockQuantity = stock,
            SellerId = seller.SellerId,
            Seller = seller,
            Status = ProductStatus.Published,
            RatingAverage = ratingAvg,
            RatingCount = ratingCount
        };
        db.Users.Add(sellerUser);
        db.SellerProfiles.Add(seller);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return (sellerUser, seller, product);
    }

    private sealed class StubSellerProvider(string externalId, Guid sellerId = default) : ICurrentSellerProvider
    {
        public string? GetExternalIdentityId() => externalId;
        public Guid GetSellerId() => sellerId;
    }

    private sealed class RecordingStockNotifier : IProductStockNotifier
    {
        public List<(int ProductId, int StockQuantity, ProductStatus Status)> Events { get; } = [];

        public Task NotifyStockUpdatedAsync(
            int productId,
            int stockQuantity,
            ProductStatus status,
            CancellationToken cancellationToken = default)
        {
            Events.Add((productId, stockQuantity, status));
            return Task.CompletedTask;
        }
    }
}
