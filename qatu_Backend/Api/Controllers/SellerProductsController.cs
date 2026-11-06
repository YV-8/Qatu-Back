using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/seller/products")]
// TODO(auth): [Authorize(Roles = "Seller")]
public sealed class SellerProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public SellerProductsController(IProductService productService)
    {
        _productService = productService;
    }

    private ObjectResult ToError(Exception ex) => ex switch
    {
        IncompleteProductException e => UnprocessableEntity(new ApiErrorDto(Code: e.Code, Details: e.Details)),
        ProductStatusConflictException e => Conflict(new ApiErrorDto(Code: e.Code, Message: e.Message)),
        SellerUnavailableException e => StatusCode(StatusCodes.Status403Forbidden,
            new ApiErrorDto(Code: e.Code, Message: e.Message)),
        _ => throw new InvalidOperationException("Unhandled exception type.", ex)
    };

    private NotFoundObjectResult ProductNotFound(int id) =>
        NotFound(new ApiErrorDto(Code: "PRODUCT_NOT_FOUND", Message: $"Product with id {id} was not found."));

    private UnprocessableEntityObjectResult InvalidStatus() =>
        UnprocessableEntity(new ApiErrorDto(
            Code: "INVALID_STATUS",
            Message: $"Status must be one of: {ProductStatusParser.AllowedNames}."));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<SellerProductListItemDto>>> ListMine(
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        ProductStatus? filter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!ProductStatusParser.TryParse(status, out var parsed)) return InvalidStatus();
            filter = parsed;
        }

        try
        {
            return Ok(await _productService.GetSellerProductsAsync(filter, cancellationToken));
        }
        catch (SellerUnavailableException ex)
        {
            return ToError(ex);
        }
    }

    [HttpPost]
    public async Task<ActionResult<ProductStatusResponseDto>> CreateProduct(
        [FromBody] PublishProductRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _productService.CreateAsync(request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (Exception ex) when (ex is IncompleteProductException or SellerUnavailableException)
        {
            return ToError(ex);
        }
    }

    [HttpPut("{productId:int}")]
    [ProducesResponseType(typeof(ProductUpdateResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductUpdateResponseDto>> UpdateProductInfo(
        int productId,
        [FromBody] UpdateProductInfoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _productService.UpdateProductInfoAsync(
                productId,
                request,
                cancellationToken);
            return Ok(result);
        }
        catch (SellerUnavailableException ex)
        {
            if (ex.Code == "PRODUCT_NOT_FOUND")
            {
                return ProductNotFound(productId);
            }
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiErrorDto(Code: ex.Code, Message: ex.Message));
        }
        catch (Exception ex) when (ex is IncompleteProductException)
        {
            return ToError(ex);
        }
    }

    [HttpPatch("{productId:int}/status")]
    [ProducesResponseType(typeof(ProductUpdateResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductUpdateResponseDto>> UpdateProductStatus(
        int productId,
        [FromBody] UpdateProductStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _productService.UpdateProductStatusAsync(
                productId,
                request,
                cancellationToken);
            return Ok(result);
        }
        catch (ProductStatusConflictException ex)
        {
            if (ex.Code == "INVALID_STATUS")
            {
                return InvalidStatus();
            }
            return Conflict(new ApiErrorDto(Code: ex.Code, Message: ex.Message));
        }
        catch (SellerUnavailableException ex)
        {
            if (ex.Code == "PRODUCT_NOT_FOUND")
            {
                return ProductNotFound(productId);
            }
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiErrorDto(Code: ex.Code, Message: ex.Message));
        }
        catch (Exception ex) when (ex is IncompleteProductException)
        {
            return ToError(ex);
        }
    }
}