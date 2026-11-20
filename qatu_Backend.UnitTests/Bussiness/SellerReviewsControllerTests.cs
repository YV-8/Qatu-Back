using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.UnitTests.Security;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class SellerReviewsControllerTests
{
    [Fact]
    public async Task Create_WithSellerInOrder_PersistsReview()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateSellerReviewDto
            {
                OrderId = fixture.Order.OrderId,
                SellerId = fixture.Seller.SellerId,
                Rating = 5,
                Comment = "  Excellent seller  "
            },
            CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<SellerReviewDto>(created.Value);
        Assert.Equal(5, dto.Rating);
        Assert.Equal("Excellent seller", dto.Comment);
        Assert.Equal(fixture.Seller.SellerId, dto.SellerId);

        var stored = Assert.Single(fixture.Database.SellerReviews);
        Assert.Equal(fixture.Buyer.UserId, stored.BuyerId);
        Assert.Equal(fixture.Order.OrderId, stored.OrderId);
    }

    [Fact]
    public async Task Create_ForSameOrderAndSellerTwice_ReturnsConflict()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);
        var request = new CreateSellerReviewDto
        {
            OrderId = fixture.Order.OrderId,
            SellerId = fixture.Seller.SellerId,
            Rating = 4
        };

        await controller.Create(request, CancellationToken.None);
        var result = await controller.Create(request, CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(conflict.Value);
        Assert.Equal("ALREADY_REVIEWED", error.Code);
        Assert.Single(fixture.Database.SellerReviews);
    }

    [Fact]
    public async Task Create_WithSellerNotInOrder_ReturnsNotFound()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateSellerReviewDto
            {
                OrderId = fixture.Order.OrderId,
                SellerId = Guid.NewGuid(),
                Rating = 4
            },
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("SELLER_NOT_IN_ORDER", error.Code);
    }

    [Fact]
    public async Task Create_WithForeignOrder_ReturnsNotFound()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateSellerReviewDto
            {
                OrderId = fixture.OtherOrder.OrderId,
                SellerId = fixture.Seller.SellerId,
                Rating = 4
            },
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("ORDER_NOT_FOUND", error.Code);
        Assert.Empty(fixture.Database.SellerReviews);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Create_WithInvalidRating_ReturnsBadRequest(int rating)
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateSellerReviewDto
            {
                OrderId = fixture.Order.OrderId,
                SellerId = fixture.Seller.SellerId,
                Rating = rating
            },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("INVALID_RATING", error.Code);
        Assert.Empty(fixture.Database.SellerReviews);
    }

    [Fact]
    public async Task Create_WithoutOrderId_ReturnsBadRequest()
    {
        var fixture = await RatingsFixture.CreateAsync();
        var controller = CreateController(fixture, RatingsFixture.BuyerSubject);

        var result = await controller.Create(
            new CreateSellerReviewDto
            {
                SellerId = fixture.Seller.SellerId,
                Rating = 4
            },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("ORDER_REQUIRED", error.Code);
    }

    private static SellerReviewsController CreateController(
        RatingsFixture fixture,
        string subject)
    {
        var httpContext = CallerTestData.CreateHttpContext(subject);
        var resolver = CallerTestData.CreateResolver(fixture.Database, httpContext);

        return new SellerReviewsController(fixture.Database, resolver);
    }
}
