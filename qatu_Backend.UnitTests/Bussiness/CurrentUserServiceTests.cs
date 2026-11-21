using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class CurrentUserServiceTests
{
    [Fact]
    public async Task GetProfileAsync_ReturnsUserAndApprovedStore()
    {
        await using var database = CreateDatabase();
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "seller-subject",
            DisplayName = "Seller",
            PhoneNumber = "+591 70000000",
            AvatarUrl = "https://example.com/avatar.png",
            Role = UserRole.Buyer,
            SellerProfile = new SellerProfile
            {
                SellerId = Guid.NewGuid(),
                UserId = Guid.NewGuid(),
                Title = "Qatu Store",
                PhoneNumber = "+591 71111111",
                Description = "Local products",
                Status = SellerStatus.Approved,
                SocialNetworks =
                [
                    new SellerSocialNetwork
                    {
                        Name = SocialNetworkName.Facebook,
                        Url = "https://facebook.com/qatu"
                    }
                ]
            }
        };
        user.SellerProfile.UserId = user.UserId;
        database.Users.Add(user);
        await database.SaveChangesAsync();

        var profile = await new CurrentUserService(database).GetProfileAsync(
            user.ExternalIdentityId,
            "seller@example.com");

        Assert.Equal("seller", profile.Role);
        Assert.True(profile.IsSeller);
        Assert.Equal("seller@example.com", profile.Email);
        Assert.Equal(user.PhoneNumber, profile.PhoneNumber);
        Assert.NotNull(profile.Store);
        Assert.Equal("Qatu Store", profile.Store.Title);
        Assert.Equal("APPROVED", profile.Store.Status);
        Assert.Equal("Facebook", Assert.Single(profile.Store.SocialNetworks).Name);
    }

    [Fact]
    public async Task GetProfileAsync_ForNewIdentity_CreatesBuyerProfile()
    {
        await using var database = CreateDatabase();

        var profile = await new CurrentUserService(database).GetProfileAsync(
            "new-subject",
            "new.user@example.com");

        Assert.Equal("new.user", profile.DisplayName);
        Assert.Equal("buyer", profile.Role);
        Assert.False(profile.IsSeller);
        Assert.Null(profile.Store);
        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Single(database.Users);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"current-user-{Guid.NewGuid()}")
            .Options;

        return new ApplicationDbContext(options);
    }
}
