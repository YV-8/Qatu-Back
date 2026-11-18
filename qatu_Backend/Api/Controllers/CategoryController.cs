using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Enums;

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

    [HttpGet("{categoryId:int}")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> GetCategoryById(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService.GetByIdAsync(categoryId, cancellationToken);
        if (category is null)
        {
            return NotFound(new ApiErrorDto(
                "CATEGORY_NOT_FOUND",
                "The category does not exist."));
        }

        return Ok(category);
    }

    [HttpPost]
    [AuthorizeRoles(AppRole.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CategoryDto>> CreateCategory(
        [FromBody] CreateCategoryRequestDto request,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService.CreateAsync(request.Name, cancellationToken);
        return CreatedAtAction(
            nameof(GetCategoryById),
            new { categoryId = category.CategoryId },
            category);
    }

    [HttpPut("{categoryId:int}")]
    [AuthorizeRoles(AppRole.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(
        int categoryId,
        [FromBody] UpdateCategoryRequestDto request,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService.UpdateAsync(
            categoryId,
            request.Name,
            cancellationToken);
        if (category is null)
        {
            return NotFound(new ApiErrorDto(
                "CATEGORY_NOT_FOUND",
                "The category does not exist."));
        }

        return Ok(category);
    }

    [HttpDelete("{categoryId:int}")]
    [AuthorizeRoles(AppRole.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCategory(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var deleted = await _categoryService.DeleteAsync(categoryId, cancellationToken);
        if (!deleted)
        {
            return NotFound(new ApiErrorDto(
                "CATEGORY_NOT_FOUND",
                "The category does not exist."));
        }

        return NoContent();
    }
}
