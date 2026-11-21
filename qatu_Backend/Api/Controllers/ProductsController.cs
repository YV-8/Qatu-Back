using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Attributes;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[ODataRouteComponent("api/v1")]
[Route("api/v1/Products")]
public sealed class ProductsController : ODataController
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [EnableQuery(
        PageSize = ODataOpenApiTransformer.MaxTop,
        MaxNodeCount = 20,
        AllowedQueryOptions =
            AllowedQueryOptions.Filter
            | AllowedQueryOptions.OrderBy
            | AllowedQueryOptions.Top
            | AllowedQueryOptions.Skip
            | AllowedQueryOptions.Count
            | AllowedQueryOptions.Select)]
    [HttpGet]
    [ProducesResponseType(typeof(IQueryable<ProductListItemDto>), StatusCodes.Status200OK)]
    public IQueryable<ProductListItemDto> Get()
    {
        var sort = HttpContext?.Request.Query["sort"].FirstOrDefault();
        return _productService.GetPublishedProducts(sort);
    }

    [HttpGet("/api/v1/products/{productId:int}")]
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
