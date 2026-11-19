using Microsoft.AspNetCore.Authorization;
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
    [AllowAnonymous]
    [EndpointSummary("List categories")]
    [EndpointDescription("Returns all categories ordered by name. This endpoint is public.")]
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
    [AllowAnonymous]
    [EndpointSummary("Get a category")]
    [EndpointDescription("Returns a category by ID. This endpoint is public.")]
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
    [EndpointSummary("Create a category")]
    [EndpointDescription("Creates a category. Requires the admin role.")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> CreateCategory(
        [FromBody] CreateCategoryRequestDto request,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService.CreateAsync(request, cancellationToken);
        if (category is null)
        {
            return Conflict(new ApiErrorDto(
                "CATEGORY_ALREADY_EXISTS", "A category with this name already exists."));
        }

        return CreatedAtAction(
            nameof(GetCategoryById),
            new { categoryId = category.CategoryId },
            category);
    }

    [HttpPut("{categoryId:int}")]
    [AuthorizeRoles(AppRole.Admin)]
    [EndpointSummary("Update a category")]
    [EndpointDescription("Replaces a category's name. Requires the admin role.")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(
        int categoryId,
        [FromBody] UpdateCategoryRequestDto request,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService.UpdateAsync(
            categoryId,
            request,
            cancellationToken);
        if (category is not null)
        {
            return Ok(category);
        }

        var existingCategory = await _categoryService.GetByIdAsync(
            categoryId,
            request,
            cancellationToken);
        if (category is not null)
        {
            return Ok(category);
        }

        var existingCategory = await _categoryService.GetByIdAsync(
            categoryId,
            cancellationToken);
        if (existingCategory is null)
        if (existingCategory is null)
        {
            return NotFound(new ApiErrorDto(
                "CATEGORY_NOT_FOUND",
                "The category does not exist."));
        }

        return Conflict(new ApiErrorDto(
            "CATEGORY_ALREADY_EXISTS",
            "A category with this name already exists."));
        return Conflict(new ApiErrorDto(
            "CATEGORY_ALREADY_EXISTS",
            "A category with this name already exists."));
    }

    [HttpDelete("{categoryId:int}")]
    [AuthorizeRoles(AppRole.Admin)]
    [EndpointSummary("Delete a category")]
    [EndpointDescription("Deletes a category. Requires the admin role.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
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
