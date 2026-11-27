using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OData.Extensions;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;
using Microsoft.OData.ModelBuilder;
using Microsoft.OData.UriParser;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductODataQueryTests
{
    [Fact]
    public void PublicSellerFilter_ReturnsOnlyPublishedProductsOfApprovedSeller()
    {
        using var context = CreateContext();
        var seller = NewSeller(SellerStatus.Approved);
        var otherSeller = NewSeller(SellerStatus.Approved);
        var suspendedSeller = NewSeller(SellerStatus.Suspended);
        AddSellerProduct(context, seller, 1, "Published", 20, ProductStatus.Published);
        AddSellerProduct(context, seller, 2, "Draft", 10, ProductStatus.Draft);
        AddSellerProduct(context, otherSeller, 3, "Other", 5, ProductStatus.Published);
        AddSellerProduct(context, suspendedSeller, 4, "Suspended", 5, ProductStatus.Published);
        context.SaveChanges();

        var service = new ProductService(new ProductRepository(context), new UnusedSellerProvider());
        var result = ApplyQuery(service.GetPublishedProducts(),
            $"?$filter=SellerId%20eq%20{seller.SellerId}&$orderby=Price%20desc&$top=10&$skip=0&$count=true");

        var product = Assert.Single(result);
        Assert.Equal(1, product.ProductId);
        Assert.Equal(seller.SellerId, product.SellerId);
        Assert.Empty(ApplyQuery(service.GetPublishedProducts(),
            $"?$filter=SellerId%20eq%20{suspendedSeller.SellerId}"));
    }

    [Fact]
    public void FilterOrderAndPagination_ApplyToAllVisibleProducts()
    {
        using var context = CreateContext();
        AddProduct(context, 1, "Cafe A", 20, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 2, "Cafe B", 10, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 3, "Cafe C", 10, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 4, "Tea", 5, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 5, "Cafe draft", 1, ProductStatus.Draft, SellerStatus.Approved);
        AddProduct(context, 6, "Cafe suspended", 1, ProductStatus.Published, SellerStatus.Suspended);
        context.SaveChanges();

        var service = new ProductService(new ProductRepository(context), new UnusedSellerProvider());
        var query = service.GetPublishedProducts();

        var firstPage = ApplyQuery(query,
            "?$filter=contains(Name,'Cafe')&$orderby=Price%20asc,ProductId%20asc&$top=2&$skip=0");
        var secondPage = ApplyQuery(query,
            "?$filter=contains(Name,'Cafe')&$orderby=Price%20asc,ProductId%20asc&$top=2&$skip=2");

        Assert.Equal(new[] { 2, 3 }, firstPage.Select(product => product.ProductId));
        Assert.Equal(new[] { 1 }, secondPage.Select(product => product.ProductId));
    }

    [Fact]
    public void Count_IsCalculatedAfterFilteringAndBeforePagination()
    {
        using var context = CreateContext();
        AddProduct(context, 1, "Cafe A", 20, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 2, "Cafe B", 10, ProductStatus.Published, SellerStatus.Approved);
        AddProduct(context, 3, "Tea", 5, ProductStatus.Published, SellerStatus.Approved);
        context.SaveChanges();

        var service = new ProductService(new ProductRepository(context), new UnusedSellerProvider());
        var httpContext = new DefaultHttpContext();
        var results = ApplyQuery(service.GetPublishedProducts(),
            "?$filter=contains(Name,'Cafe')&$orderby=ProductId&$top=1&$count=true", httpContext);

        Assert.Single(results);
        Assert.Equal(2, httpContext.Request.ODataFeature().TotalCount);
    }

    [Fact]
    public async Task SellerFilterCountAndPagination_StayScopedToCurrentSeller()
    {
        using var context = CreateContext();
        var seller = NewSeller(SellerStatus.Approved);
        var otherSeller = NewSeller(SellerStatus.Approved);
        AddSellerProduct(context, seller, 1, "Cafe A", 20, ProductStatus.Published);
        AddSellerProduct(context, seller, 2, "Cafe B", 10, ProductStatus.Published);
        AddSellerProduct(context, seller, 3, "Cafe C", 30, ProductStatus.Draft);
        AddSellerProduct(context, otherSeller, 4, "Cafe other", 5, ProductStatus.Published);
        await context.SaveChangesAsync();

        var service = new ProductService(
            new ProductRepository(context), new SellerProvider(seller.SellerId));
        var products = await service.GetSellerProductsAsync();
        var requestContext = new DefaultHttpContext();
        var result = ApplySellerQuery(products,
            "?$filter=Status%20eq%20'published'&$orderby=Price%20asc&$top=1&$count=true",
            requestContext);

        Assert.Equal(2, Assert.Single(result).ProductId);
        Assert.Equal(2, requestContext.Request.ODataFeature().TotalCount);

        var nextPage = ApplySellerQuery(products,
            "?$filter=Status%20eq%20'published'&$orderby=Price%20asc&$top=1&$skip=1");
        Assert.Equal(1, Assert.Single(nextPage).ProductId);
    }

    [Fact]
    public async Task SellerProducts_WhenSellerIsNotApproved_Throws()
    {
        using var context = CreateContext();
        var seller = NewSeller(SellerStatus.Suspended);
        context.SellerProfiles.Add(seller);
        await context.SaveChangesAsync();
        var service = new ProductService(
            new ProductRepository(context), new SellerProvider(seller.SellerId));

        await Assert.ThrowsAsync<SellerUnavailableException>(
            () => service.GetSellerProductsAsync());
    }

    private static IQueryable<SellerProductListItemDto> ApplySellerQuery(
        IQueryable<SellerProductListItemDto> query, string queryString, HttpContext? httpContext = null)
    {
        var modelBuilder = new ODataConventionModelBuilder();
        modelBuilder.ComplexType<CategoryDto>();
        modelBuilder.EntitySet<SellerProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        var queryContext = new ODataQueryContext(
            modelBuilder.GetEdmModel(), typeof(SellerProductListItemDto), new ODataPath());
        var context = httpContext ?? new DefaultHttpContext();
        context.Request.QueryString = new QueryString(queryString);
        var options = new ODataQueryOptions<SellerProductListItemDto>(queryContext, context.Request);
        return (IQueryable<SellerProductListItemDto>)options.ApplyTo(query);
    }

    private static IQueryable<ProductListItemDto> ApplyQuery(
        IQueryable<ProductListItemDto> query, string queryString, HttpContext? httpContext = null)
    {
        var modelBuilder = new ODataConventionModelBuilder();
        modelBuilder.ComplexType<CategoryDto>();
        modelBuilder.EntitySet<ProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        var queryContext = new ODataQueryContext(
            modelBuilder.GetEdmModel(), typeof(ProductListItemDto), new ODataPath());
        var context = httpContext ?? new DefaultHttpContext();
        context.Request.QueryString = new QueryString(queryString);
        var options = new ODataQueryOptions<ProductListItemDto>(queryContext, context.Request);

        return (IQueryable<ProductListItemDto>)options.ApplyTo(query);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static void AddProduct(
        ApplicationDbContext context, int id, string name, decimal price,
        ProductStatus status, SellerStatus sellerStatus)
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = $"iam-{id}",
            DisplayName = $"Seller {id}"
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
            Name = name,
            Price = price,
            SellerId = seller.SellerId,
            Seller = seller,
            Status = status
        });
    }

    private static SellerProfile NewSeller(SellerStatus status)
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Seller"
        };
        return new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = user.UserId,
            User = user,
            Status = status
        };
    }

    private static void AddSellerProduct(ApplicationDbContext context, SellerProfile seller,
        int id, string name, decimal price, ProductStatus status)
    {
        context.Products.Add(new Product
        {
            ProductId = id,
            Name = name,
            Price = price,
            SellerId = seller.SellerId,
            Seller = seller,
            Status = status
        });
    }

    private sealed class SellerProvider(Guid sellerId) : ICurrentSellerProvider
    {
        public Guid GetSellerId() => sellerId;
    }

    private sealed class UnusedSellerProvider : ICurrentSellerProvider
    {
        public Guid GetSellerId() => throw new NotSupportedException();
    }
}
