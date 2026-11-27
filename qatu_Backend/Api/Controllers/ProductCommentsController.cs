using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Tags("Products")]
[Route("api/v1/products/{productId:int}/comments")]
public sealed class ProductCommentsController : ControllerBase
{
    private readonly ICallerResolver _callerResolver;
    private readonly IProductCommentService _commentService;

    public ProductCommentsController(
        ICallerResolver callerResolver,
        IProductCommentService commentService)
    {
        _callerResolver = callerResolver;
        _commentService = commentService;
    }

    [HttpGet]
    [AllowAnonymous]
    [EndpointSummary("List comments and ratings for a published product")]
    [EndpointDescription("Returns a public page of non-empty comments and ratings for a published product, newest first. Page starts at 1; limit defaults to 20 and cannot exceed 100.")]
    [ProducesResponseType(typeof(ProductCommentsPageResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List(
        [FromRoute] int productId,
        CancellationToken cancellationToken,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int limit = 20)
    {
        try
        {
            var comments = await _commentService.GetByProductAsync(
                productId,
                page,
                limit,
                cancellationToken);
            return Ok(comments);
        }
        catch (ProductCommentException ex)
        {
            return StatusCode(ex.StatusCode, new ApiErrorDto(ex.Code, ex.Message));
        }
    }

    [HttpPost]
    [AuthorizeRoles(AppRole.Buyer)]
    [EnableRateLimiting("ProductCommentsPolicy")]
    [EndpointSummary("Create a comment and rating for a purchased product")]
    [EndpointDescription("Allows an authenticated Buyer who purchased the published product to submit one plain-text comment (max 500 chars) and rating (1-5).")]
    [ProducesResponseType(typeof(ProductCommentResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Create(
        [FromRoute] int productId,
        [FromBody] CreateProductCommentRequestDto request,
        CancellationToken cancellationToken)
    {
        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var caller = resolution.Caller!;
        try
        {
            var created = await _commentService.CreateAsync(
                productId,
                caller.UserId,
                caller.DisplayName,
                request,
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, created);
        }
        catch (ProductCommentException ex)
        {
            return StatusCode(ex.StatusCode, new ApiErrorDto(ex.Code, ex.Message));
        }
    }
}
