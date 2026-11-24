using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.UnitTests.Security;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class RatingsControllerTests
{
    [Fact]
    public async Task Create_WithOwnedOrderItem_PersistsRating()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateProductRatingDto
            {
                OrderItemId = fixture.OrderItem.OrderItemId,
                Rating = 4,
                Comment = "  Great product  "
            },
            CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<ProductRatingDto>(created.Value);
        Assert.Equal(4, dto.Rating);
        Assert.Equal("Great product", dto.Comment);
        Assert.Equal(fixture.OrderItem.OrderItemId, dto.OrderItemId);

        var stored = Assert.Single(fixture.Database.ProductRatings);
        Assert.Equal(fixture.Product.ProductId, stored.ProductId);
        Assert.Equal(fixture.Buyer.UserId, stored.UserId);
    }

    [Fact]
    public async Task Create_ForSameOrderItemTwice_ReturnsConflict()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);
        var request = new CreateProductRatingDto
        {
            OrderItemId = fixture.OrderItem.OrderItemId,
            Rating = 5
        };

        await controller.Create(request, CancellationToken.None);
        var result = await controller.Create(request, CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(conflict.Value);
        Assert.Equal("ALREADY_RATED", error.Code);
        Assert.Single(fixture.Database.ProductRatings);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Create_WithInvalidRating_ReturnsBadRequest(int rating)
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateProductRatingDto
            {
                OrderItemId = fixture.OrderItem.OrderItemId,
                Rating = rating
            },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("INVALID_RATING", error.Code);
        Assert.Empty(fixture.Database.ProductRatings);
    }

    [Fact]
    public async Task Create_WithoutOrderItem_ReturnsBadRequest()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateProductRatingDto { Rating = 5 },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("ORDER_ITEM_REQUIRED", error.Code);
    }

    [Fact]
    public async Task Create_WithForeignOrderItem_ReturnsNotFound()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateProductRatingDto
            {
                OrderItemId = fixture.OtherOrderItem.OrderItemId,
                Rating = 5
            },
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("ORDER_ITEM_NOT_FOUND", error.Code);
        Assert.Empty(fixture.Database.ProductRatings);
    }

    [Fact]
    public async Task Eligibility_WithExistingRating_ReturnsExistingRating()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        await controller.Create(
            new CreateProductRatingDto
            {
                OrderItemId = fixture.OrderItem.OrderItemId,
                Rating = 3,
                Comment = "Fine"
            },
            CancellationToken.None);

        var result = await controller.GetEligibility(
            fixture.Product.ProductId,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var eligibility = Assert.IsType<ProductRatingEligibilityDto>(ok.Value);
        Assert.False(eligibility.CanRate);
        Assert.NotNull(eligibility.ExistingRating);
        Assert.Equal(3, eligibility.ExistingRating!.Rating);
        Assert.Equal("Fine", eligibility.ExistingRating.Comment);
    }

    [Fact]
    public async Task Eligibility_WithUnratedOrderItem_AllowsRating()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.GetEligibility(
            fixture.Product.ProductId,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var eligibility = Assert.IsType<ProductRatingEligibilityDto>(ok.Value);
        Assert.True(eligibility.CanRate);
        Assert.Null(eligibility.ExistingRating);
    }

    [Fact]
    public async Task Eligibility_WithoutPurchase_DisallowsRating()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var other = new Domain.Entities.User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "ratings-no-purchase",
            DisplayName = "No Purchase",
            IsActive = true
        };
        fixture.Database.Users.Add(other);
        await fixture.Database.SaveChangesAsync();

        var controller = CreateController(fixture, other.ExternalIdentityId);

        var result = await controller.GetEligibility(
            fixture.Product.ProductId,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var eligibility = Assert.IsType<ProductRatingEligibilityDto>(ok.Value);
        Assert.False(eligibility.CanRate);
        Assert.Null(eligibility.ExistingRating);
    }

    [Fact]
    public async Task Eligibility_ForUnknownProduct_ReturnsNotFound()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.GetEligibility(999_999, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("PRODUCT_NOT_FOUND", error.Code);
    }

    private static RatingsController CreateController(
        RatingsFixture fixture,
        string subject)
    {
        var httpContext = CallerTestData.CreateHttpContext(subject);
        var resolver = CallerTestData.CreateResolver(fixture.Database, httpContext);

        return new RatingsController(fixture.Database, resolver);
    }
}
