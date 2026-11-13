using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class DashboardControllerTests
{
    [Fact]
    public async Task GetStats_ReturnsRoleCountsAndTotals()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.GetStats(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var stats = Assert.IsType<DashboardStatsDto>(ok.Value);
        Assert.Equal(2, stats.Buyers);
        Assert.Equal(1, stats.Sellers);
        Assert.Equal(4, stats.Clients);
        Assert.Equal(3, stats.Products);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"dashboard-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);

        var sellerProfileId = Guid.NewGuid();
        var sellerUserId = Guid.NewGuid();
        database.Users.AddRange(
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-admin",
                DisplayName = "Site Admin",
                Role = UserRole.Admin,
                IsActive = true
            },
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-buyer-1",
                DisplayName = "Buyer One",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-buyer-2",
                DisplayName = "Buyer Two",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = sellerUserId,
                ExternalIdentityId = "sub-seller",
                DisplayName = "Seller Sam",
                Role = UserRole.Seller,
                IsActive = true,
                SellerProfile = new SellerProfile
                {
                    SellerId = sellerProfileId,
                    UserId = sellerUserId,
                    Status = SellerStatus.Approved
                }
            });

        database.Products.AddRange(
            new Product { Name = "Keyboard", Price = 10m, SellerId = sellerProfileId },
            new Product { Name = "Mouse", Price = 5m, SellerId = sellerProfileId },
            new Product { Name = "Monitor", Price = 200m, SellerId = sellerProfileId });

        database.SaveChanges();
        return database;
    }

    private static DashboardController CreateController(ApplicationDbContext database) =>
        new(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
}
