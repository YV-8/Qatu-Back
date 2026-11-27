using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public sealed class ProductCommentException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public ProductCommentException(int statusCode, string code, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }
}

public sealed partial class ProductCommentService : IProductCommentService
{
    public const int MaxCommentLength = 500;
    public const int DefaultRating = 5;

    private readonly ApplicationDbContext _db;

    public ProductCommentService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ProductCommentsPageResponseDto> GetByProductAsync(
        int productId,
        int page = 1,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || limit is < 1 or > 100)
        {
            throw new ProductCommentException(
                400,
                "INVALID_PAGINATION",
                "Page must be at least 1 and limit must be between 1 and 100.");
        }

        var product = await _db.Products
            .FirstOrDefaultAsync(
                p => p.ProductId == productId && p.Status == ProductStatus.Published,
                cancellationToken);

        if (product is null)
        {
            throw new ProductCommentException(
                404,
                "PRODUCT_NOT_FOUND",
                $"Published product {productId} was not found.");
        }

        var query = _db.ProductRatings
            .AsNoTracking()
            .Where(pr => pr.ProductId == productId && !string.IsNullOrWhiteSpace(pr.Comment));

        var total = await query.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * limit;
        if (offset >= total)
        {
            return new ProductCommentsPageResponseDto([], page, limit, total);
        }

        var rows = await query
            .OrderByDescending(pr => pr.CreatedAt)
            .ThenByDescending(pr => pr.ProductRatingId)
            .Skip((int)offset)
            .Take(limit)
            .Select(pr => new
            {
                pr.ProductRatingId,
                pr.ProductId,
                pr.UserId,
                AuthorName = pr.User.DisplayName,
                pr.Comment,
                pr.Rating,
                pr.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var data = rows
            .Select(r => new ProductCommentResponseDto(
                r.ProductRatingId,
                r.ProductId,
                new ProductCommentAuthorDto(r.UserId, r.AuthorName),
                r.Comment!,
                r.Rating,
                r.CreatedAt))
            .ToList();

        return new ProductCommentsPageResponseDto(data, page, limit, total);
    }

    public async Task<ProductCommentResponseDto> CreateAsync(
        int productId,
        Guid buyerId,
        string buyerName,
        CreateProductCommentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var sanitizedBody = SanitizeToPlainText(request.Body);
        if (string.IsNullOrWhiteSpace(sanitizedBody))
        {
            throw new ProductCommentException(
                422,
                "COMMENT_EMPTY",
                "Comment body cannot be empty or whitespace.");
        }

        if (sanitizedBody.Length > MaxCommentLength)
        {
            throw new ProductCommentException(
                422,
                "COMMENT_TOO_LONG",
                $"Comment body cannot exceed {MaxCommentLength} characters.");
        }

        var ratingValue = request.Rating ?? DefaultRating;
        if (ratingValue is < 1 or > 5)
        {
            throw new ProductCommentException(
                422,
                "INVALID_RATING",
                "Rating must be between 1 and 5.");
        }

        var product = await _db.Products
            .FirstOrDefaultAsync(
                p => p.ProductId == productId && p.Status == ProductStatus.Published,
                cancellationToken);

        if (product is null)
        {
            throw new ProductCommentException(
                404,
                "PRODUCT_NOT_FOUND",
                $"Published product {productId} was not found.");
        }

        var hasPurchased = await _db.OrderItems
            .AsNoTracking()
            .AnyAsync(
                oi => oi.ProductId == productId
                    && oi.Order.BuyerId == buyerId
                    && (oi.Order.Status == OrderStatus.Paid
                        || oi.Order.Status == OrderStatus.Completed),
                cancellationToken);

        if (!hasPurchased)
        {
            throw new ProductCommentException(
                403,
                "PURCHASE_REQUIRED",
                "Only buyers who have purchased this product can comment and rate it.");
        }

        var alreadyCommented = await _db.ProductRatings
            .AsNoTracking()
            .AnyAsync(
                pr => pr.UserId == buyerId && pr.ProductId == productId,
                cancellationToken);

        if (alreadyCommented)
        {
            throw new ProductCommentException(
                409,
                "COMMENT_ALREADY_EXISTS",
                "You have already submitted a comment and rating for this product.");
        }

        var now = DateTime.UtcNow;
        var entity = new ProductRating
        {
            ProductId = productId,
            UserId = buyerId,
            Rating = ratingValue,
            Comment = sanitizedBody,
            CreatedAt = now,
            UpdatedAt = null
        };

        _db.ProductRatings.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        await RecalculateAggregatesAsync(product, cancellationToken);

        return new ProductCommentResponseDto(
            entity.ProductRatingId,
            entity.ProductId,
            new ProductCommentAuthorDto(buyerId, buyerName),
            sanitizedBody,
            entity.Rating,
            entity.CreatedAt);
    }

    private async Task RecalculateAggregatesAsync(
        Product product,
        CancellationToken cancellationToken)
    {
        var productRatings = await _db.ProductRatings
            .AsNoTracking()
            .Where(r => r.ProductId == product.ProductId)
            .Select(r => r.Rating)
            .ToListAsync(cancellationToken);

        product.RatingCount = productRatings.Count;
        product.RatingAverage = productRatings.Count == 0
            ? null
            : Math.Round(productRatings.Average(), 2);

        var seller = await _db.SellerProfiles
            .FirstOrDefaultAsync(s => s.SellerId == product.SellerId, cancellationToken);

        if (seller is not null)
        {
            var sellerRatings = await _db.ProductRatings
                .AsNoTracking()
                .Where(r => r.Product.SellerId == seller.SellerId)
                .Select(r => r.Rating)
                .ToListAsync(cancellationToken);

            seller.RatingCount = sellerRatings.Count;
            seller.RatingAverage = sellerRatings.Count == 0
                ? null
                : Math.Round(sellerRatings.Average(), 2);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public static string SanitizeToPlainText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var decoded = WebUtility.HtmlDecode(raw);
        var withoutScripts = ScriptStyleTagRegex().Replace(decoded, string.Empty);
        var withoutTags = HtmlTagRegex().Replace(withoutScripts, string.Empty);
        return WhitespaceRegex().Replace(withoutTags, " ").Trim();
    }

    [GeneratedRegex(@"<(script|style)[^>]*>.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptStyleTagRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
