using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class ProductsControllerSearchTests
{
    [Theory]
    [InlineData("qu")]
    [InlineData("café")]
    public async Task GetPaged_WhenQueryLengthIsValid_ReturnsOk(string q)
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Query = q },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(1, service.GetPagedCallCount);
        Assert.Equal(q, service.ReceivedRequest?.Query);
    }

    [Fact]
    public async Task GetPaged_WhenQueryIsExactly100Characters_ReturnsOk()
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Query = new string('a', 100) },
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
            new ProductListRequestDto { Query = q },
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
            new ProductListRequestDto { Query = "zzzz" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResultDto<ProductListItemDto>>(ok.Value);
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Theory]
    [InlineData("INVALID_SORT")]
    [InlineData("QUERY_TOO_SHORT")]
    [InlineData("QUERY_TOO_LONG")]
    [InlineData("INVALID_PRICE_RANGE")]
    [InlineData("UNKNOWN_CATEGORY")]
    public async Task GetPaged_WhenTheServiceRejectsAFilter_ReturnsBadRequestWithTheCode(
        string code)
    {
        var service = new FakeProductService
        {
            ExceptionToThrow = new ProductFilterException(code, "rejected")
        };
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto(),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal(code, error.Code);
        Assert.Equal("rejected", error.Message);
    }

    [Theory]
    [InlineData("newest")]
    [InlineData("price_asc")]
    [InlineData("price_desc")]
    [InlineData("rating")]
    public async Task GetPaged_PassesTheSortToTheService(string sort)
    {
        var service = new FakeProductService();
        var controller = new ProductsController(service);

        var result = await controller.GetPaged(
            new ProductListRequestDto { Sort = sort },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(sort, service.ReceivedRequest?.Sort);
    }

    [Fact]
    public async Task GetPaged_WhenSomethingUnexpectedFails_DoesNotHideTheError()
    {
        // Unexpected errors are not filter errors: they must reach the global
        // exception handler (generic 500) instead of becoming a 400.
        var service = new FakeProductService
        {
            UnexpectedException = new InvalidOperationException("database down")
        };
        var controller = new ProductsController(service);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.GetPaged(new ProductListRequestDto(), CancellationToken.None));
    }

    private sealed class FakeProductService : IProductService
    {
        public ProductListRequestDto? ReceivedRequest { get; private set; }
        public int GetPagedCallCount { get; private set; }
        public ProductFilterException? ExceptionToThrow { get; init; }
        public Exception? UnexpectedException { get; init; }

        public Task<PagedResultDto<ProductListItemDto>> GetPagedAsync(
            ProductListRequestDto request,
            CancellationToken cancellationToken = default)
        {
            GetPagedCallCount++;
            ReceivedRequest = request;

            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            if (UnexpectedException is not null)
            {
                throw UnexpectedException;
            }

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