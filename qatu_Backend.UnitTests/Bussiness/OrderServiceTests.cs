using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using Xunit;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class OrderServiceTests
{
    [Fact]
    public async Task GetHistoryAsync_ReturnsOnlyBuyerOrdersNewestFirstAcrossPages()
    {
        await using var context = CreateContext();
        var buyerId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        context.Orders.AddRange(
            new Order { OrderId = 1, BuyerId = buyerId, CreatedAt = now.AddDays(-1) },
            new Order { OrderId = 2, BuyerId = buyerId, CreatedAt = now },
            new Order { OrderId = 3, BuyerId = buyerId, CreatedAt = now },
            new Order { OrderId = 4, BuyerId = Guid.NewGuid(), CreatedAt = now.AddDays(1) });
        await context.SaveChangesAsync();
        var service = new OrderService(context);

        var firstPage = await service.GetHistoryAsync(buyerId, page: 1, pageSize: 2);
        var secondPage = await service.GetHistoryAsync(buyerId, page: 2, pageSize: 2);
        var beyondLastPage = await service.GetHistoryAsync(buyerId, page: int.MaxValue, pageSize: 100);
        var emptyHistory = await service.GetHistoryAsync(Guid.NewGuid());

        Assert.Equal(new[] { 3, 2 }, firstPage.Items.Select(order => order.OrderId));
        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(2, firstPage.PageSize);
        Assert.Equal(1, Assert.Single(secondPage.Items).OrderId);
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Empty(beyondLastPage.Items);
        Assert.Equal(3, beyondLastPage.TotalCount);
        Assert.Empty(emptyHistory.Items);
        Assert.Equal(0, emptyHistory.TotalCount);
    }

    [Fact]
    public async Task GetHistoryAsync_UsesPurchaseSnapshotsAfterProductChanges()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var service = new OrderService(context);
        var created = await service.CreateAsync(buyerId, "history-snapshot", new CreateOrderRequestDto
        {
            Items = [new CreateOrderItemRequestDto { ProductId = product.ProductId, Quantity = 2 }]
        });
        var savedProduct = await context.Products.SingleAsync();
        savedProduct.Name = "Updated product";
        savedProduct.Price = 999m;
        savedProduct.Status = ProductStatus.Withdrawn;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var history = await service.GetHistoryAsync(buyerId);

        var order = Assert.Single(history.Items);
        Assert.Equal(created.OrderId, order.OrderId);
        Assert.Equal(57.5m, order.TotalAmount);
        var item = Assert.Single(order.Items);
        Assert.Equal("Taza artesanal", item.ProductName);
        Assert.Equal(28.75m, item.UnitPrice);
        Assert.Equal(2, item.Quantity);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetHistoryAsync_RejectsInvalidPagination(int page, int pageSize)
    {
        await using var context = CreateContext();
        var exception = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(context).GetHistoryAsync(Guid.NewGuid(), page, pageSize));

        Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
        Assert.Equal("INVALID_PAGINATION", exception.Code);
    }

    [Fact]
    public async Task CreateAsync_SnapshotsProductAndRetryReturnsOriginalOrder()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var service = new OrderService(context);
        var request = new CreateOrderRequestDto { ProductId = product.ProductId, Quantity = 2 };

        var created = await service.CreateAsync(buyerId, "retry-key", request);

        Assert.Equal("pending", created.Status);
        Assert.Equal(57.5m, created.TotalAmount);
        Assert.Equal("USD", created.Currency);
        var createdItem = Assert.Single(created.Items);
        Assert.Equal("Taza artesanal", createdItem.ProductName);
        Assert.Equal(28.75m, createdItem.UnitPrice);
        Assert.Equal("USD", createdItem.Currency);

        var savedProduct = await context.Products.SingleAsync();
        savedProduct.Name = "Nombre actualizado";
        savedProduct.Price = 99m;
        await context.SaveChangesAsync();

        var retry = await service.CreateAsync(buyerId, "retry-key", request);

        Assert.Equal(created.OrderId, retry.OrderId);
        Assert.Equal(createdItem.ProductName, Assert.Single(retry.Items).ProductName);
        Assert.Equal(createdItem.UnitPrice, Assert.Single(retry.Items).UnitPrice);
        Assert.Equal(createdItem.Currency, Assert.Single(retry.Items).Currency);
        Assert.Equal(1, await context.Orders.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_RejectsReusingKeyWithDifferentRequest()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var service = new OrderService(context);

        await service.CreateAsync(
            buyerId,
            "same-key",
            new CreateOrderRequestDto { ProductId = product.ProductId, Quantity = 1 });

        var exception = await Assert.ThrowsAsync<OrderException>(() => service.CreateAsync(
            buyerId,
            "same-key",
            new CreateOrderRequestDto { ProductId = product.ProductId, Quantity = 3 }));

        Assert.Equal(StatusCodes.Status409Conflict, exception.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", exception.Code);
        Assert.Equal(1, await context.Orders.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_RequiresIdempotencyKey()
    {
        await using var context = CreateContext();
        var service = new OrderService(context);

        var exception = await Assert.ThrowsAsync<OrderException>(() => service.CreateAsync(
            Guid.NewGuid(),
            " ",
            new CreateOrderRequestDto { ProductId = 1, Quantity = 1 }));

        Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", exception.Code);
    }

    [Fact]
    public async Task CreateAsync_MultipleProductsSnapshotsEachItemAndRetryIgnoresOrder()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var second = new Product
        {
            Name = "Plato",
            Price = 12m,
            StockQuantity = 4,
            SellerId = product.SellerId,
            Status = ProductStatus.Published
        };
        context.Products.Add(second);
        await context.SaveChangesAsync();
        var firstItem = new CreateOrderItemRequestDto { ProductId = product.ProductId, Quantity = 2 };
        var secondItem = new CreateOrderItemRequestDto { ProductId = second.ProductId, Quantity = 3 };
        var service = new OrderService(context);

        var created = await service.CreateAsync(buyerId, "cart", new CreateOrderRequestDto
        {
            Items = [firstItem, secondItem]
        });
        second.Name = "Plato actualizado";
        second.Price = 20m;
        await context.SaveChangesAsync();
        var retry = await service.CreateAsync(buyerId, "cart", new CreateOrderRequestDto
        {
            Items = [secondItem, firstItem]
        });

        Assert.Equal(created.OrderId, retry.OrderId);
        Assert.Equal("Plato", retry.Items.Single(item => item.ProductId == second.ProductId).ProductName);
        Assert.Equal(12m, retry.Items.Single(item => item.ProductId == second.ProductId).UnitPrice);
        Assert.Equal(93.5m, created.TotalAmount);
        Assert.Equal("USD", created.Currency);
        Assert.Equal(2, created.Items.Count);
        Assert.Collection(created.Items,
            item =>
            {
                Assert.Equal("Taza artesanal", item.ProductName);
                Assert.Equal(28.75m, item.UnitPrice);
                Assert.Equal(2, item.Quantity);
                Assert.Equal("USD", item.Currency);
            },
            item =>
            {
                Assert.Equal("Plato", item.ProductName);
                Assert.Equal(12m, item.UnitPrice);
                Assert.Equal(3, item.Quantity);
                Assert.Equal("USD", item.Currency);
            });

        var exception = await Assert.ThrowsAsync<OrderException>(() => service.CreateAsync(
            buyerId, "cart", new CreateOrderRequestDto { Items = [firstItem] }));
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", exception.Code);
        Assert.Equal(StatusCodes.Status409Conflict, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_RejectsEmptyInvalidOrDuplicateItems()
    {
        await using var context = CreateContext();
        var service = new OrderService(context);
        var item = new CreateOrderItemRequestDto { ProductId = 1, Quantity = 1 };
        CreateOrderRequestDto[] requests =
        [
            new() { Items = [] },
            new() { Items = [null] },
            new() { Items = [new CreateOrderItemRequestDto { ProductId = 1, Quantity = 0 }] },
            new() { Items = [item, item] },
            new() { Items = [item], ProductId = 1, Quantity = 1 }
        ];

        foreach (var request in requests)
        {
            var exception = await Assert.ThrowsAsync<OrderException>(() =>
                service.CreateAsync(Guid.NewGuid(), "invalid", request));
            Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
        }

        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task CreateAsync_RejectsMissingProductsAndNonUsdPrices()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var service = new OrderService(context);
        var missing = await Assert.ThrowsAsync<OrderException>(() =>
            service.CreateAsync(buyerId, "missing", new CreateOrderRequestDto
            {
                Items =
                [
                    new CreateOrderItemRequestDto { ProductId = product.ProductId, Quantity = 1 },
                    new CreateOrderItemRequestDto { ProductId = 99999, Quantity = 1 }
                ]
            }));
        Assert.Equal("PRODUCT_NOT_FOUND", missing.Code);

        var trackedProduct = await context.Products.SingleAsync();
        trackedProduct.Currency = "EUR";
        await context.SaveChangesAsync();
        var nonUsd = await Assert.ThrowsAsync<OrderException>(() =>
            service.CreateAsync(buyerId, "currency", new CreateOrderRequestDto
            {
                Items = [new CreateOrderItemRequestDto { ProductId = product.ProductId, Quantity = 1 }]
            }));
        Assert.Equal("UNSUPPORTED_CURRENCY", nonUsd.Code);
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task CreateAsync_RejectsTotalOutsideDatabasePrecision()
    {
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var trackedProduct = await context.Products.SingleAsync();
        trackedProduct.Price = 2000m;
        trackedProduct.StockQuantity = int.MaxValue;
        await context.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(context).CreateAsync(buyerId, "large", new CreateOrderRequestDto
            {
                Items = [new CreateOrderItemRequestDto { ProductId = product.ProductId, Quantity = int.MaxValue }]
            }));

        Assert.Equal("ORDER_TOTAL_TOO_LARGE", exception.Code);
        Assert.Empty(context.Orders);
    }

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Withdrawn)]
    [InlineData(ProductStatus.Archived)]
    public async Task CreateAsync_RejectsUnpublishedProduct(ProductStatus status)
    {
        // Arrange
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        await context.Products.ForEachAsync(row => row.Status = status);
        await context.SaveChangesAsync();

        // Act
        var error = await Assert.ThrowsAsync<OrderException>(() => new OrderService(context)
            .CreateAsync(buyerId, "unpublished", new() { ProductId = product.ProductId, Quantity = 1 }));

        // Assert
        Assert.Equal(404, error.StatusCode);
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task CreateAsync_RejectsOwnProduct()
    {
        // Arrange
        await using var context = CreateContext();
        var (_, product) = await SeedProductAsync(context);
        var ownerId = product.Seller.UserId;

        // Act
        var error = await Assert.ThrowsAsync<OrderException>(() => new OrderService(context)
            .CreateAsync(ownerId, "own-product", new() { ProductId = product.ProductId, Quantity = 1 }));

        // Assert
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("OWN_PRODUCT_PURCHASE", error.Code);
        Assert.Empty(context.Orders);
        Assert.Equal(4, (await context.Products.SingleAsync()).StockQuantity);
    }

    [Theory]
    [InlineData(ProductStatus.Published, 4, 5)]
    [InlineData(ProductStatus.OutOfStock, 0, 1)]
    public async Task CreateAsync_RejectsInsufficientStockWithAvailableQuantity(ProductStatus status, int stock, int quantity)
    {
        // Arrange
        await using var context = CreateContext();
        var (buyerId, product) = await SeedProductAsync(context);
        var tracked = await context.Products.SingleAsync();
        tracked.Status = status;
        tracked.StockQuantity = stock;
        await context.SaveChangesAsync();

        // Act
        var error = await Assert.ThrowsAsync<OrderException>(() => new OrderService(context)
            .CreateAsync(buyerId, "no-stock", new() { ProductId = product.ProductId, Quantity = quantity }));

        // Assert
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("INSUFFICIENT_STOCK", error.Code);
        Assert.Equal(product.ProductId, error.ProductId);
        Assert.Equal(stock, error.AvailableQuantity);
        Assert.Empty(context.Orders);
        Assert.Equal(stock, (await context.Products.SingleAsync()).StockQuantity);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<(Guid BuyerId, Product Product)> SeedProductAsync(
        ApplicationDbContext context)
    {
        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Buyer"
        };
        var sellerUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Seller"
        };
        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = sellerUser.UserId,
            User = sellerUser,
            Status = SellerStatus.Approved,
            Title = "Tienda",
            PhoneNumber = "123456789"
        };
        var product = new Product
        {
            Name = "Taza artesanal",
            Price = 28.75m,
            StockQuantity = 4,
            SellerId = seller.SellerId,
            Seller = seller,
            Status = ProductStatus.Published
        };

        context.Users.AddRange(buyer, sellerUser);
        context.SellerProfiles.Add(seller);
        context.Products.Add(product);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        return (buyer.UserId, product);
    }
}
