using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/categories")]
public sealed class CategoryController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoryController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyCollection<CategoryDto>),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<CategoryDto>>> GetCategories(
        CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(cancellationToken);
        return Ok(categories);
    }
}
