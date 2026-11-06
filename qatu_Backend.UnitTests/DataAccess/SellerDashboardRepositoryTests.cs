using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class SellerDashboardRepositoryTests
{
    private const int LowStockThreshold = 5;

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static SellerProfile AddSeller(
        ApplicationDbContext context,
        string externalIdentityId,
        SellerStatus status)
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = externalIdentityId,
            DisplayName = "Tienda Qatu"
        };

        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = user.UserId,
            User = user,
            Status = status
        };

        context.Users.Add(user);
        context.SellerProfiles.Add(seller);
        context.SaveChanges();
        return seller;
    }

    private static void AddProduct(
        ApplicationDbContext context,
        SellerProfile seller,
        string name,
        ProductStatus status,
        int stockQuantity)
    {
        context.Products.Add(new Product
        {
            Name = name,
            Price = 10m,
            StockQuantity = stockQuantity,
            SellerId = seller.SellerId,
            Status = status
        });
        context.SaveChanges();
    }

    [Fact]
    public async Task GetDashboardByUserAsync_CountsOnlyTheProductsOfThatSeller()
    {
        using var context = CreateContext();
        var seller = AddSeller(context, "iam-seller-1", SellerStatus.Approved);
        var otherSeller = AddSeller(context, "iam-seller-2", SellerStatus.Approved);

        AddProduct(context, seller, "Borrador", ProductStatus.Draft, 10);
        AddProduct(context, seller, "Publicado", ProductStatus.Published, 10);
        AddProduct(context, seller, "Despublicado", ProductStatus.Archived, 10);
        AddProduct(context, seller, "Retirado", ProductStatus.Withdrawn, 10);
        AddProduct(context, otherSeller, "Ajeno", ProductStatus.Published, 10);

        var snapshot = await new ProductRepository(context).GetDashboardByUserAsync(
            "iam-seller-1", LowStockThreshold);

        Assert.NotNull(snapshot);
        Assert.Equal(seller.SellerId, snapshot.SellerId);
        Assert.Equal("Tienda Qatu", snapshot.StoreName);
        Assert.Equal(1, snapshot.CountsByStatus[ProductStatus.Draft]);
        Assert.Equal(1, snapshot.CountsByStatus[ProductStatus.Published]);
        Assert.Equal(1, snapshot.CountsByStatus[ProductStatus.Archived]);
        Assert.Equal(1, snapshot.CountsByStatus[ProductStatus.Withdrawn]);
    }

    [Fact]
    public async Task GetDashboardByUserAsync_SplitsLowStockAndOutOfStock()
    {
        using var context = CreateContext();
        var seller = AddSeller(context, "iam-seller-1", SellerStatus.Approved);

        AddProduct(context, seller, "Charango", ProductStatus.Published, 5);
        AddProduct(context, seller, "Poncho", ProductStatus.Published, 2);
        AddProduct(context, seller, "Sal", ProductStatus.Published, 6);
        AddProduct(context, seller, "Aguayo", ProductStatus.Published, 0);

        var snapshot = await new ProductRepository(context).GetDashboardByUserAsync(
            "iam-seller-1", LowStockThreshold);

        Assert.NotNull(snapshot);
        Assert.Equal(
            new[] { "Poncho", "Charango" },
            snapshot.LowStock.Select(product => product.Name));
        Assert.Equal(
            new[] { 2, 5 },
            snapshot.LowStock.Select(product => product.StockQuantity));
        Assert.Equal(
            new[] { "Aguayo" },
            snapshot.OutOfStock.Select(product => product.Name));
    }

    [Fact]
    public async Task GetDashboardByUserAsync_ReturnsNullWhenTheCallerIsNotASeller()
    {
        using var context = CreateContext();
        AddSeller(context, "iam-seller-1", SellerStatus.Approved);

        var snapshot = await new ProductRepository(context).GetDashboardByUserAsync(
            "iam-buyer-1", LowStockThreshold);

        Assert.Null(snapshot);
    }

    [Theory]
    [InlineData(SellerStatus.Pending)]
    [InlineData(SellerStatus.Rejected)]
    [InlineData(SellerStatus.Suspended)]
    public async Task GetDashboardByUserAsync_KeepsTheSellerStatusForTheService(
        SellerStatus status)
    {
        using var context = CreateContext();
        AddSeller(context, "iam-seller-1", status);

        var snapshot = await new ProductRepository(context).GetDashboardByUserAsync(
            "iam-seller-1", LowStockThreshold);

        Assert.NotNull(snapshot);
        Assert.Equal(status, snapshot.SellerStatus);
    }

    [Fact]
    public async Task GetDashboardByUserAsync_ReturnsZeroCountsForAWorkspaceWithoutProducts()
    {
        using var context = CreateContext();
        AddSeller(context, "iam-seller-1", SellerStatus.Approved);

        var snapshot = await new ProductRepository(context).GetDashboardByUserAsync(
            "iam-seller-1", LowStockThreshold);

        Assert.NotNull(snapshot);
        Assert.Empty(snapshot.CountsByStatus);
        Assert.Empty(snapshot.LowStock);
        Assert.Empty(snapshot.OutOfStock);
    }
}
