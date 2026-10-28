using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class ProductRepositoryVisibilityTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static int AddProduct(
        ApplicationDbContext context,
        ProductStatus status,
        SellerStatus sellerStatus,
        int id)
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = $"iam-{id}",
            DisplayName = $"Vendedor {id}"
        };
        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = user.UserId,
            User = user,
            Status = sellerStatus
        };
        context.Products.Add(new Product
        {
            ProductId = id,
            Name = $"Producto {id}",
            SellerId = seller.SellerId,
            Seller = seller,
            Status = status
        });
        context.SaveChanges();
        return id;
    }

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Archived)]
    public async Task NonPublishedProducts_AreHiddenFromListAndDetails(
        ProductStatus status)
    {
        using var context = CreateContext();
        var id = AddProduct(context, status, SellerStatus.Approved, 1);
        var repository = new ProductRepository(context);

        var (items, total) = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published);

        Assert.Empty(items);
        Assert.Equal(0, total);
        Assert.Null(await repository.GetDetailsAsync(id));
    }

    [Theory]
    [InlineData(SellerStatus.Suspended)]
    [InlineData(SellerStatus.Pending)]
    [InlineData(SellerStatus.Rejected)]
    public async Task ProductsOfNonActiveSellers_AreHiddenFromListAndDetails(
        SellerStatus sellerStatus)
    {
        using var context = CreateContext();
        var id = AddProduct(context, ProductStatus.Published, sellerStatus, 1);
        var repository = new ProductRepository(context);

        var (items, total) = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published);

        Assert.Empty(items);
        Assert.Equal(0, total);
        Assert.Null(await repository.GetDetailsAsync(id));
    }

    [Fact]
    public async Task PublishedProductOfApprovedSeller_IsVisible()
    {
        using var context = CreateContext();
        var id = AddProduct(
            context, ProductStatus.Published, SellerStatus.Approved, 1);
        AddProduct(context, ProductStatus.Draft, SellerStatus.Approved, 2);
        AddProduct(context, ProductStatus.Published, SellerStatus.Suspended, 3);
        var repository = new ProductRepository(context);

        var (items, total) = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published);

        Assert.Equal(1, total);
        Assert.Equal(id, Assert.Single(items).ProductId);
        Assert.NotNull(await repository.GetDetailsAsync(id));
    }

    [Fact]
    public async Task Owner_StillSeesAllTheirProducts()
    {
        using var context = CreateContext();
        AddProduct(context, ProductStatus.Draft, SellerStatus.Suspended, 1);
        AddProduct(context, ProductStatus.Archived, SellerStatus.Suspended, 2);
        var sellerId = context.Products.First().SellerId;
        var repository = new ProductRepository(context);

        var products = await repository.GetBySellerAsync(sellerId);

        Assert.Single(products);
        Assert.Equal(ProductStatus.Draft, products.First().Status);
    }
}
