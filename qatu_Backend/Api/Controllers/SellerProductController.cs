/*
[ApiController]
[Route("api/v1/seller/products")]
public sealed class SellerProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public SellerProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpPost("{id:int}/publish")]
    [ProducesResponseType(typeof(ProductStatusResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(IncompleteProductErrorDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductStatusResponseDto>> Publish(
        int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _productService.PublishAsync(id, cancellationToken);
            if (result is null)
                return NotFound(new { message = $"Product with id {id} was not found." });

            return Ok(result);
        }
        catch (IncompleteProductException ex)
        {
            return UnprocessableEntity(new IncompleteProductErrorDto(ex.Code, ex.Details));
        }
    }

    [HttpPost("{id:int}/unpublish")]
    [ProducesResponseType(typeof(ProductStatusResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductStatusResponseDto>> Unpublish(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _productService.UnpublishAsync(id, cancellationToken);
        if (result is null)
            return NotFound(new { message = $"Product with id {id} was not found." });

        return Ok(result);
    }
}
*/
