using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    [ProducesResponseType(
    typeof(PagedResultDto<ProductListItemDto>),
    StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResultDto<ProductListItemDto>>> GetPaged(
    [FromQuery] ProductListRequestDto request,
    CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var length = request.Q.Trim().Length;

            if (length < 2)
            {
                return BadRequest(new ApiErrorDto(
                    "QUERY_TOO_SHORT",
                    "Query must have at least 2 characters."));
            }

            if (length > 100)
            {
                return BadRequest(new ApiErrorDto(
                    "QUERY_TOO_LONG",
                    "Query must have at most 100 characters."));
            }
        }

        var result = await _productService.GetPagedAsync(
            request,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{productId:int}")]
    [ProducesResponseType(typeof(ProductDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailsDto>> GetDetails(
        int productId,
        CancellationToken cancellationToken)
    {
        var product = await _productService.GetDetailsAsync(
            productId,
            cancellationToken);

        if (product is null)
        {
            return NotFound(new
            {
                Message = $"I cannnt find productId {productId}."
            });
        }

        return Ok(product);
    }
}
