using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class SellerRequestServiceTests
{
    [Fact]
    public async Task GetMineAsync_ReturnsLatestRequestWithNetworks()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);
        database.SellerRequests.AddRange(
            new SellerRequest
            {
                UserId = buyer.UserId,
                Description = "Older request",
                Status = SellerRequestStatus.Rejected,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            },
            new SellerRequest
            {
                UserId = buyer.UserId,
                Title = "Newest Store",
                PhoneNumber = "+591 70000000",
                Description = "Newest request",
                Status = SellerRequestStatus.Pending,
                SocialNetworks =
                [
                    new SellerRequestSocialNetwork
                    {
                        Name = SocialNetworkName.Instagram,
                        Url = "https://instagram.com/newest"
                    }
                ]
            });
        await database.SaveChangesAsync();

        var result = await new SellerRequestService(database)
            .GetMineAsync(buyer.UserId);

        Assert.NotNull(result);
        Assert.Equal("Newest Store", result.Title);
        Assert.Equal("PENDING", result.Status);
        Assert.Equal("Instagram", Assert.Single(result.SocialNetworks).Name);
    }

    [Fact]
    public async Task GetMineAsync_WithoutRequests_ReturnsNull()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);

        var result = await new SellerRequestService(database)
            .GetMineAsync(buyer.UserId);

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateAsync_SavesAllFieldsAsPending()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);
        var service = new SellerRequestService(database);

        var result = await service.CreateAsync(
            buyer.UserId,
            buyer.DisplayName,
            "Qatu Store",
            "+591 70000000",
            "Productos locales",
            [new SellerSocialNetworkDto
            {
                Name = "Instagram",
                Url = "https://instagram.com/qatu"
            }]);

        var saved = await database.SellerRequests
            .Include(sellerRequest => sellerRequest.SocialNetworks)
            .SingleAsync();

        Assert.Equal("PENDING", result.Status);
        Assert.Equal("Qatu Store", saved.Title);
        Assert.Equal("+591 70000000", saved.PhoneNumber);
        Assert.Equal("Productos locales", saved.Description);
        Assert.Equal(SellerRequestStatus.Pending, saved.Status);
        Assert.Equal(SocialNetworkName.Instagram, Assert.Single(saved.SocialNetworks).Name);
    }

    [Fact]
    public async Task CreateAsync_WithPendingRequest_ThrowsConflict()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);
        database.SellerRequests.Add(new SellerRequest
        {
            UserId = buyer.UserId,
            Title = "Existing",
            PhoneNumber = "+591 1",
            Description = "Existing request",
            Status = SellerRequestStatus.Pending
        });
        await database.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<SellerRequestConflictException>(
            () => new SellerRequestService(database).CreateAsync(
                buyer.UserId,
                buyer.DisplayName,
                "New",
                "+591 2",
                "New request",
                null));

        Assert.Equal("SELLER_REQUEST_PENDING", exception.Code);
    }

    [Fact]
    public async Task CreateAsync_AfterRejection_AllowsImmediateReapplicationUpToThreeTimes()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);
        for (var i = 0; i < 3; i++)
        {
            database.SellerRequests.Add(new SellerRequest
            {
                UserId = buyer.UserId,
                Title = $"Rejected {i + 1}",
                PhoneNumber = "+591 1",
                Description = "Rejected request",
                Status = SellerRequestStatus.Rejected,
                CreatedAt = DateTime.UtcNow.AddMinutes(-10 + i),
                ReviewedAt = DateTime.UtcNow.AddMinutes(-5 + i)
            });
        }
        await database.SaveChangesAsync();

        var result = await new SellerRequestService(database).CreateAsync(
            buyer.UserId,
            buyer.DisplayName,
            "Reapplication 3",
            "+591 2",
            "Updated store details",
            null);

        Assert.Equal("PENDING", result.Status);
        Assert.Equal(3, result.RejectionCount);
        Assert.Equal(1, result.RemainingReapplications);
    }

    [Fact]
    public async Task CreateAsync_AfterFourthRejection_ThrowsLimitReached()
    {
        await using var database = CreateDatabase();
        var buyer = await AddBuyerAsync(database);
        for (var i = 0; i < 4; i++)
        {
            database.SellerRequests.Add(new SellerRequest
            {
                UserId = buyer.UserId,
                Title = $"Rejected {i + 1}",
                PhoneNumber = "+591 1",
                Description = "Rejected request",
                Status = SellerRequestStatus.Rejected,
                CreatedAt = DateTime.UtcNow.AddMinutes(-10 + i),
                ReviewedAt = DateTime.UtcNow.AddMinutes(-5 + i)
            });
        }
        await database.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<SellerRequestConflictException>(
            () => new SellerRequestService(database).CreateAsync(
                buyer.UserId,
                buyer.DisplayName,
                "Over limit",
                "+591 2",
                "Attempt 5",
                null));

        Assert.Equal("SELLER_REQUEST_LIMIT_REACHED", exception.Code);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"seller-request-service-{Guid.NewGuid()}")
            .Options;

        return new ApplicationDbContext(options);
    }

    private static async Task<User> AddBuyerAsync(ApplicationDbContext database)
    {
        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = $"buyer-{Guid.NewGuid()}",
            DisplayName = "Buyer",
            Role = UserRole.Buyer
        };
        database.Users.Add(buyer);
        await database.SaveChangesAsync();
        return buyer;
    }
}
