using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class ProductsControllerSearchTests
{
    [Fact]
    public void Get_ReturnsThePublishedProductsQueryable()
    {
        var product = new ProductListItemDto
        {
            ProductId = 12,
            Name = "Producto",
            Price = 25,
            StockQuantity = 4,
            Tags = Array.Empty<CategoryDto>()
        };
        var service = new FakeProductService
        {
            PublishedProducts = new[] { product }.AsQueryable()
        };
        var controller = new ProductsController(service);

        var result = controller.Get();

        Assert.Same(service.PublishedProducts, result);
        Assert.Equal(product, Assert.Single(result));
    }

    [Fact]
    public void Get_EnablesOnlyBoundedODataQueryOptions()
    {
        var getAction = typeof(ProductsController).GetMethod(nameof(ProductsController.Get));
        var query = Assert.Single(
            getAction!.GetCustomAttributes(typeof(EnableQueryAttribute), inherit: true));
        var enableQuery = Assert.IsType<EnableQueryAttribute>(query);

        Assert.Equal(100, enableQuery.PageSize);
        Assert.Equal(20, enableQuery.MaxNodeCount);
        Assert.Equal(
            AllowedQueryOptions.Filter
                | AllowedQueryOptions.OrderBy
                | AllowedQueryOptions.Top
                | AllowedQueryOptions.Skip
                | AllowedQueryOptions.Count
                | AllowedQueryOptions.Select,
            enableQuery.AllowedQueryOptions);
    }

    private sealed class FakeProductService : IProductService
    {
        public IQueryable<ProductListItemDto> PublishedProducts { get; init; } =
            Array.Empty<ProductListItemDto>().AsQueryable();
        public ProductListRequestDto? ReceivedRequest { get; private set; }
        public int GetPagedCallCount { get; private set; }
        public ProductFilterException? ExceptionToThrow { get; init; }
        public Exception? UnexpectedException { get; init; }

        public IQueryable<ProductListItemDto> GetPublishedProducts() => PublishedProducts;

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

        public ProductStatusResponseDto? CreateResult { get; set; } = new(1, "published");
        public IncompleteProductException? CreateException { get; set; }
        public IReadOnlyCollection<SellerProductListItemDto> SellerProducts { get; set; } =
            Array.Empty<SellerProductListItemDto>();
        public ProductStatus? ReceivedSellerStatus { get; private set; }
        public int GetSellerProductsCallCount { get; private set; }

        public Task<ProductStatusResponseDto> CreateAsync(
            PublishProductRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (CreateException is not null)
                throw CreateException;

            return Task.FromResult(CreateResult!);
        }

        public Task<IReadOnlyCollection<SellerProductListItemDto>> GetSellerProductsAsync(
            ProductStatus? status,
            CancellationToken cancellationToken = default)
        {
            GetSellerProductsCallCount++;
            ReceivedSellerStatus = status;
            return Task.FromResult(SellerProducts);
        }

        public Task<ProductUpdateResponseDto> UpdateProductInfoAsync(
            int productId,
            UpdateProductInfoRequestDto request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ProductUpdateResponseDto> UpdateProductStatusAsync(
            int productId,
            UpdateProductStatusRequestDto request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Theory]
    [InlineData("published")]
    [InlineData("draft")]
    public async Task SellerCreate_WhenServiceCreatesProduct_Returns201WithStatus(string status)
    {
        var service = new FakeProductService
        {
            CreateResult = new ProductStatusResponseDto(10, status)
        };
        var controller = new SellerProductsController(service);

        var result = await controller.CreateProduct(new PublishProductRequestDto { Name = "Producto" });

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(201, created.StatusCode);
        Assert.Equal(status, Assert.IsType<ProductStatusResponseDto>(created.Value).Status);
    }

    [Fact]
    public async Task SellerCreate_WhenDraftMinimumIsInvalid_Returns422WithDetails()
    {
        var service = new FakeProductService
        {
            CreateException = new IncompleteProductException(new[]
            {
                new ValidationErrorDetailDto("name", "Name is required.")
            })
        };
        var controller = new SellerProductsController(service);

        var result = await controller.CreateProduct(new PublishProductRequestDto());

        var unprocessable = Assert.IsType<UnprocessableEntityObjectResult>(result.Result);
        var error = Assert.IsType<ApiErrorDto>(unprocessable.Value);
        Assert.Equal("INCOMPLETE_PRODUCT", error.Code);
        Assert.Contains(error.Details!, detail => detail.Field == "name");
    }

    [Fact]
    public async Task ListMine_WithValidStatusPassesParsedStatusToService()
    {
        var service = new FakeProductService();
        var controller = new SellerProductsController(service);

        var result = await controller.ListMine("draft", CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(ProductStatus.Draft, service.ReceivedSellerStatus);
        Assert.Equal(1, service.GetSellerProductsCallCount);
    }

    [Fact]
    public async Task ListMine_WithInvalidStatusReturns422WithoutCallingService()
    {
        var service = new FakeProductService();
        var controller = new SellerProductsController(service);

        var result = await controller.ListMine("unknown", CancellationToken.None);

        Assert.IsType<UnprocessableEntityObjectResult>(result.Result);
        Assert.Equal(0, service.GetSellerProductsCallCount);
    }
}