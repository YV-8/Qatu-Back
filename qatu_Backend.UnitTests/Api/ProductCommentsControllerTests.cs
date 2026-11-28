using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.UnitTests.Api;

public sealed class ProductCommentsControllerTests
{
    [Fact]
    public async Task List_AnonymousRequest_ForwardsPaginationAndReturnsEnvelope()
    {
        // Arrange
        var expected = new ProductCommentsPageResponseDto(
            [new ProductCommentResponseDto(7, 3,
                new ProductCommentAuthorDto(Guid.NewGuid(), "Buyer"),
                "Question", 5, DateTime.UtcNow)], 2, 1, 4);
        var service = new StubCommentService(expected);
        // Listing does not need to resolve an authenticated caller.
        var controller = new ProductCommentsController(null!, service);

        // Act
        var response = await controller.List(3, CancellationToken.None, page: 2, limit: 1);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(response);
        Assert.Same(expected, Assert.IsType<ProductCommentsPageResponseDto>(ok.Value));
        Assert.Equal((3, 2, 1), service.Request);
        var method = typeof(ProductCommentsController).GetMethod(nameof(ProductCommentsController.List))!;
        Assert.True(Attribute.IsDefined(method, typeof(AllowAnonymousAttribute)));
    }

    private sealed class StubCommentService(ProductCommentsPageResponseDto response) : IProductCommentService
    {
        public (int ProductId, int Page, int Limit) Request { get; private set; }

        public Task<ProductCommentsPageResponseDto> GetByProductAsync(
            int productId, int page = 1, int limit = 20, CancellationToken cancellationToken = default)
        {
            Request = (productId, page, limit);
            return Task.FromResult(response);
        }

        public Task<ProductCommentResponseDto> CreateAsync(
            int productId, Guid buyerId, string buyerName, CreateProductCommentRequestDto request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
