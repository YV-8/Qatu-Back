using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class ProductRepositorySortTests
{
    private static readonly DateTime Today = new(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static void AddProduct(
        ApplicationDbContext context,
        int id,
        decimal price,
        int daysOld,
        params int[] ratings)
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
            Status = SellerStatus.Approved
        };
        var product = new Product
        {
            ProductId = id,
            Name = $"Producto {id}",
            Price = price,
            SellerId = seller.SellerId,
            Seller = seller,
            Status = ProductStatus.Published,
            CreatedAt = Today.AddDays(-daysOld)
        };

        foreach (var value in ratings)
        {
            product.Ratings.Add(new ProductRating { UserId = Guid.NewGuid(), Rating = value });
        }

        context.Products.Add(product);
        context.SaveChanges();
    }

    /// <summary>
    /// Catalog built with ties on purpose (same price, same date, same rating),
    /// to prove that the id breaks them:
    ///   id  price  days old  rating
    ///   1    50      5        5.0
    ///   2    20      1        4.0
    ///   3    50      3        none (counts as 0)
    ///   4    20      1        5.0
    ///   5    80      2        3.5
    /// </summary>
    private static ApplicationDbContext CreateCatalog()
    {
        var context = CreateContext();
        AddProduct(context, 1, 50m, 5, 5, 5);
        AddProduct(context, 2, 20m, 1, 4);
        AddProduct(context, 3, 50m, 3);
        AddProduct(context, 4, 20m, 1, 5);
        AddProduct(context, 5, 80m, 2, 3, 4);
        return context;
    }

    private static int[] Ids(IEnumerable<ProductListItem> items) =>
        items.Select(item => item.ProductId).ToArray();

    [Theory]
    [InlineData(ProductSort.Newest, new[] { 2, 4, 5, 3, 1 })]
    [InlineData(ProductSort.PriceAsc, new[] { 2, 4, 1, 3, 5 })]
    [InlineData(ProductSort.PriceDesc, new[] { 5, 1, 3, 2, 4 })]
    [InlineData(ProductSort.RatingDesc, new[] { 1, 4, 2, 5, 3 })]
    public async Task GetPagedAsync_OrdersAsExpected_AndTheIdBreaksTies(
        ProductSort sort,
        int[] expected)
    {
        using var context = CreateCatalog();
        var repository = new ProductRepository(context);

        var result = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published, sort: sort);

        Assert.Equal(expected, Ids(result.Items));
        Assert.Equal(5, result.TotalCount);
    }

    [Fact]
    public async Task GetPagedAsync_WithoutSort_ReturnsNewestFirst()
    {
        using var context = CreateCatalog();
        var repository = new ProductRepository(context);

        var result = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published);

        Assert.Equal(new[] { 2, 4, 5, 3, 1 }, Ids(result.Items));
    }

    [Theory]
    [InlineData(ProductSort.Newest)]
    [InlineData(ProductSort.PriceAsc)]
    [InlineData(ProductSort.PriceDesc)]
    [InlineData(ProductSort.RatingDesc)]
    public async Task GetPagedAsync_PagesNeverRepeatOrSkipProducts(ProductSort sort)
    {
        using var context = CreateCatalog();
        var repository = new ProductRepository(context);

        var all = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published, sort: sort);

        var paged = new List<int>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await repository.GetPagedAsync(
                page, 2, null, null, ProductStatus.Published, sort: sort);
            paged.AddRange(Ids(result.Items));
        }

        Assert.Equal(Ids(all.Items), paged);
        Assert.Equal(5, paged.Distinct().Count());
    }

    [Fact]
    public async Task GetPagedAsync_SortsOnlyTheProductsLeftByTheFilters()
    {
        using var context = CreateCatalog();
        var repository = new ProductRepository(context);

        var result = await repository.GetPagedAsync(
            1, 10, null, null, ProductStatus.Published,
            minPrice: 30m,
            sort: ProductSort.PriceDesc);

        Assert.Equal(new[] { 5, 1, 3 }, Ids(result.Items));
        Assert.Equal(3, result.TotalCount);
    }
}