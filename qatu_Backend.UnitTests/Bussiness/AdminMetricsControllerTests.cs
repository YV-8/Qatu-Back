using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class AdminMetricsControllerTests
{
    [Fact]
    public async Task GetUserMetrics_CountsActiveSellersRegisteredUsersAndBuyersWithOrders()
    {
        await using var database = await CreateDatabaseAsync();
        var controller = new AdminMetricsController(database);

        var result = await controller.GetUserMetrics(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var metrics = Assert.IsType<AdminUserMetricsDto>(ok.Value);
        Assert.Equal(2, metrics.ActiveSellers);
        Assert.Equal(6, metrics.RegisteredUsers);
        Assert.Equal(2, metrics.BuyersWithOrders);
    }

    [Fact]
    public async Task GetUserMetrics_WithoutOrders_ReturnsZeroBuyersWithOrders()
    {
        await using var database = await CreateDatabaseAsync(withOrders: false);
        var controller = new AdminMetricsController(database);

        var result = await controller.GetUserMetrics(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var metrics = Assert.IsType<AdminUserMetricsDto>(ok.Value);
        Assert.Equal(0, metrics.BuyersWithOrders);
        Assert.Equal(2, metrics.ActiveSellers);
    }

    private static async Task<ApplicationDbContext> CreateDatabaseAsync(bool withOrders = true)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"admin-metrics-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);

        var admin = CreateUser("admin-sub", "Admin", UserRole.Admin);
        var activeSellerOne = CreateUser("seller-1-sub", "Seller One", UserRole.Seller);
        var activeSellerTwo = CreateUser("seller-2-sub", "Seller Two", UserRole.Seller);
        var inactiveSeller = CreateUser(
            "seller-3-sub",
            "Seller Three",
            UserRole.Seller,
            isActive: false);
        var buyerOne = CreateUser("buyer-1-sub", "Buyer One", UserRole.Buyer);
        var buyerTwo = CreateUser("buyer-2-sub", "Buyer Two", UserRole.Buyer);

        database.Users.AddRange(
            admin,
            activeSellerOne,
            activeSellerTwo,
            inactiveSeller,
            buyerOne,
            buyerTwo);

        if (withOrders)
        {
            database.Orders.AddRange(
                CreateOrder(buyerOne),
                CreateOrder(buyerOne),
                CreateOrder(buyerTwo));
        }

        await database.SaveChangesAsync();
        return database;
    }

    private static User CreateUser(
        string externalIdentityId,
        string displayName,
        UserRole role,
        bool isActive = true) =>
        new()
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = externalIdentityId,
            DisplayName = displayName,
            Role = role,
            IsActive = isActive
        };

    private static Order CreateOrder(User buyer)
    {
        var order = new Order
        {
            BuyerId = buyer.UserId,
            Status = OrderStatus.Paid,
            TotalAmount = 10m,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        return order;
    }
}
