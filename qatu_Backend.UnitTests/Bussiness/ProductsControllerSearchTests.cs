using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class ProductsControllerSearchTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("  a  ")]
    public async Task GetPaged_WhenQueryIsTooShort_ReturnsBadRequestWithCode(string q)
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = q },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("QUERY_TOO_SHORT", error.Code);
        Assert.Equal(0, service.GetPagedCallCount);
    }

    [Fact]
    public async Task GetPaged_WhenQueryIsTooLong_ReturnsBadRequestWithCode()
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = new string('a', 101) },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("QUERY_TOO_LONG", error.Code);
        Assert.Equal(0, service.GetPagedCallCount);
    }

    [Theory]
    [InlineData("qu")]
    [InlineData("café")]
    public async Task GetPaged_WhenQueryLengthIsValid_ReturnsOk(string q)
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = q },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(1, service.GetPagedCallCount);
        Assert.Equal(q, service.ReceivedRequest?.Q);
    }

    [Fact]
    public async Task GetPaged_WhenQueryIsExactly100Characters_ReturnsOk()
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = new string('a', 100) },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetPaged_WhenQueryIsBlank_ReturnsOkWithoutSearch(string? q)
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = q },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(1, service.GetPagedCallCount);
    }

    [Fact]
    public async Task GetPaged_WhenNoProductsMatch_ReturnsOkWithEmptyItems()
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Q = "zzzz" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResultDto<ProductListItemDto>>(ok.Value);
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    private sealed class FakeProductService : IProductService
    {
        public ProductListRequestDto? ReceivedRequest { get; private set; }
        public int GetPagedCallCount { get; private set; }

        public Task<PagedResultDto<ProductListItemDto>> GetPagedAsync(
            ProductListRequestDto request,
            CancellationToken cancellationToken = default)
        {
            GetPagedCallCount++;
            ReceivedRequest = request;

            return Task.FromResult(new PagedResultDto<ProductListItemDto>
            {
                Items = new List<ProductListItemDto>(),
                Page = request.Page,
                PageSize = request.PageSize,
                TotalCount = 0
            });
        }

        public Task<ProductDetailsDto?> GetDetailsAsync(
            int productId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}