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
        savedProduct.Currency = "EUR";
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
