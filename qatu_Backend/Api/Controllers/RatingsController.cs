using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/ratings")]
public sealed class RatingsController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ICallerResolver? _callerResolver;

    public RatingsController(
        ApplicationDbContext db,
        ICallerResolver? callerResolver = null)
    {
        _db = db;
        _callerResolver = callerResolver;
    }

    [HttpPost]
    [AuthorizeRoles(AppRole.Buyer)]
    [ProducesResponseType(typeof(ProductRatingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        CreateProductRatingDto request,
        CancellationToken cancellationToken)
    {
        var resolution = await ResolveCallerAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        if (request.OrderItemId is not int orderItemId || orderItemId <= 0)
        {
            return BadRequest(new ApiErrorDto(
                "ORDER_ITEM_REQUIRED",
                "orderItemId is required."));
        }

        if (request.Rating is not int rating || rating is < 1 or > 5)
        {
            return BadRequest(new ApiErrorDto(
                "INVALID_RATING",
                "Rating must be an integer between 1 and 5."));
        }

        var comment = NormalizeComment(request.Comment);
        if (comment is null && !string.IsNullOrWhiteSpace(request.Comment))
        {
            return BadRequest(new ApiErrorDto(
                "INVALID_COMMENT",
                "Comment must be at most 1000 characters."));
        }

        var caller = resolution.Caller!;
        var orderItem = await _db.OrderItems
            .AsNoTracking()
            .Include(item => item.Order)
            .FirstOrDefaultAsync(item => item.OrderItemId == orderItemId, cancellationToken);

        if (orderItem is null || orderItem.Order.BuyerId != caller.UserId)
        {
            return NotFound(new ApiErrorDto(
                "ORDER_ITEM_NOT_FOUND",
                "The ordered item does not exist for the authenticated buyer."));
        }

        var alreadyRated = await _db.ProductRatings
            .AnyAsync(r => r.OrderItemId == orderItemId, cancellationToken);

        if (alreadyRated)
        {
            return AlreadyRated();
        }

        var productRating = new ProductRating
        {
            UserId = caller.UserId,
            ProductId = orderItem.ProductId,
            OrderItemId = orderItemId,
            Rating = rating,
            Comment = comment
        };

        _db.ProductRatings.Add(productRating);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // The database unique index is the authority under concurrent
            // duplicate requests; the pre-check above only covers the common case.
            return AlreadyRated();
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ToDto(productRating));
    }

    [HttpGet("/api/v1/products/{productId:int}/rating-eligibility")]
    [AuthorizeRoles(AppRole.Buyer)]
    [ProducesResponseType(typeof(ProductRatingEligibilityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEligibility(
        int productId,
        CancellationToken cancellationToken)
    {
        var resolution = await ResolveCallerAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var productExists = await _db.Products
            .AnyAsync(product => product.ProductId == productId, cancellationToken);

        if (!productExists)
        {
            return NotFound(new ApiErrorDto(
                "PRODUCT_NOT_FOUND",
                "The product does not exist."));
        }

        var caller = resolution.Caller!;
        var existing = await _db.ProductRatings
            .AsNoTracking()
            .Where(ratingRow => ratingRow.UserId == caller.UserId
                && ratingRow.ProductId == productId)
            .OrderByDescending(ratingRow => ratingRow.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var canRate = await _db.OrderItems
            .AnyAsync(
                item => item.ProductId == productId
                    && item.Order.BuyerId == caller.UserId
                    && !_db.ProductRatings.Any(ratingRow =>
                        ratingRow.OrderItemId == item.OrderItemId),
                cancellationToken);

        return Ok(new ProductRatingEligibilityDto
        {
            ProductId = productId,
            CanRate = existing is null && canRate,
            ExistingRating = existing is null ? null : ToDto(existing)
        });
    }

    private async Task<CallerResolution> ResolveCallerAsync(
        CancellationToken cancellationToken)
    {
        if (_callerResolver is null)
        {
            throw new InvalidOperationException(
                "Ratings require authentication and caller resolution.");
        }

        return await _callerResolver.ResolveAsync(cancellationToken);
    }

    private IActionResult AlreadyRated() =>
        Conflict(new ApiErrorDto(
            "ALREADY_RATED",
            "This ordered item has already been rated."));

    private static string? NormalizeComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return null;
        }

        return comment.Length <= 1000 ? comment.Trim() : null;
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    private static ProductRatingDto ToDto(ProductRating rating) =>
        new()
        {
            Id = rating.ProductRatingId,
            ProductId = rating.ProductId,
            OrderItemId = rating.OrderItemId,
            Rating = rating.Rating,
            Comment = rating.Comment,
            CreatedAt = rating.CreatedAt
        };
}
