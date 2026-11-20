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
[Route("api/v1/seller-reviews")]
public sealed class SellerReviewsController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ICallerResolver? _callerResolver;

    public SellerReviewsController(
        ApplicationDbContext db,
        ICallerResolver? callerResolver = null)
    {
        _db = db;
        _callerResolver = callerResolver;
    }

    [HttpPost]
    [AuthorizeRoles(AppRole.Buyer)]
    [ProducesResponseType(typeof(SellerReviewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        CreateSellerReviewDto request,
        CancellationToken cancellationToken)
    {
        if (_callerResolver is null)
        {
            throw new InvalidOperationException(
                "Seller reviews require authentication and caller resolution.");
        }

        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        if (request.OrderId is not int orderId || orderId <= 0)
        {
            return BadRequest(new ApiErrorDto(
                "ORDER_REQUIRED",
                "orderId is required."));
        }

        if (request.SellerId is not Guid sellerId || sellerId == Guid.Empty)
        {
            return BadRequest(new ApiErrorDto(
                "SELLER_REQUIRED",
                "sellerId is required."));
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
        var order = await _db.Orders
            .AsNoTracking()
            .Include(existingOrder => existingOrder.Items)
            .FirstOrDefaultAsync(existingOrder => existingOrder.OrderId == orderId, cancellationToken);

        if (order is null || order.BuyerId != caller.UserId)
        {
            return NotFound(new ApiErrorDto(
                "ORDER_NOT_FOUND",
                "The order does not exist for the authenticated buyer."));
        }

        var sellerInOrder = order.Items.Any(item => item.SellerId == sellerId);
        if (!sellerInOrder)
        {
            return NotFound(new ApiErrorDto(
                "SELLER_NOT_IN_ORDER",
                "The order does not contain items from this seller."));
        }

        var alreadyReviewed = await _db.SellerReviews
            .AnyAsync(
                review => review.OrderId == orderId && review.SellerId == sellerId,
                cancellationToken);

        if (alreadyReviewed)
        {
            return AlreadyReviewed();
        }

        var sellerReview = new SellerReview
        {
            OrderId = orderId,
            SellerId = sellerId,
            BuyerId = caller.UserId,
            Rating = rating,
            Comment = comment
        };

        _db.SellerReviews.Add(sellerReview);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return AlreadyReviewed();
        }

        return StatusCode(
            StatusCodes.Status201Created,
            new SellerReviewDto
            {
                Id = sellerReview.SellerReviewId,
                OrderId = sellerReview.OrderId,
                SellerId = sellerReview.SellerId,
                Rating = sellerReview.Rating,
                Comment = sellerReview.Comment,
                CreatedAt = sellerReview.CreatedAt
            });
    }

    private IActionResult AlreadyReviewed() =>
        Conflict(new ApiErrorDto(
            "ALREADY_REVIEWED",
            "This order has already been reviewed for this seller."));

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
}
