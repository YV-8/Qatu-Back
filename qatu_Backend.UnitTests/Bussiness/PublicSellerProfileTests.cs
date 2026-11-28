using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class PublicSellerProfileTests
{
    [Theory]
    [InlineData(SellerStatus.Approved)]
    [InlineData(SellerStatus.Suspended)]
    [InlineData(SellerStatus.Pending)]
    [InlineData(SellerStatus.Rejected)]
    public async Task GetProfile_OnlyExposesApprovedProfilesWithoutPrivateContactData(SellerStatus status)
    {
        using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "private-identity",
            DisplayName = "Seller name",
            PhoneNumber = "private-user-phone",
            AvatarUrl = "https://example.com/avatar.png"
        };
        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = user.UserId,
            User = user,
            Title = "Public title",
            Description = "Public description",
            PhoneNumber = "private-seller-phone",
            Status = status,
            RatingAverage = 4.5,
            RatingCount = 2
        };
        context.SellerProfiles.Add(seller);
        await context.SaveChangesAsync();
        var controller = new SellersController(new PublicSellerService(new PublicSellerRepository(context)));

        var response = await controller.GetProfile(seller.SellerId, default);
        if (status != SellerStatus.Approved)
        {
            Assert.IsType<NotFoundObjectResult>(response.Result);
            return;
        }

        var profile = Assert.IsType<PublicSellerProfileDto>(Assert.IsType<OkObjectResult>(response.Result).Value);
        Assert.Equal(seller.SellerId, profile.SellerId);
        Assert.Equal(seller.Title, profile.Name);
        Assert.Equal(seller.Description, profile.Description);
        Assert.Equal(user.DisplayName, profile.DisplayName);
        Assert.Equal(user.AvatarUrl, profile.AvatarUrl);
        Assert.Equal(4.5, profile.Rating.Average);
        var json = JsonSerializer.Serialize(profile);
        Assert.DoesNotContain("Phone", json);
        Assert.DoesNotContain("Email", json);
        Assert.DoesNotContain("private-", json);
        Assert.IsType<NotFoundObjectResult>((await controller.GetProfile(Guid.NewGuid(), default)).Result);
    }
}
