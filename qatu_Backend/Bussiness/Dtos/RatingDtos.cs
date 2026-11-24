namespace qatu_Backend.Bussiness.Dtos;

public sealed class CreateProductRatingDto
{
    public int? OrderItemId { get; init; }
    public int? Rating { get; init; }
    public string? Comment { get; init; }
}

public sealed class ProductRatingDto
{
    public int Id { get; init; }
    public int ProductId { get; init; }
    public int? OrderItemId { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAt { get; init; }
}

public sealed class ProductRatingEligibilityDto
{
    public int ProductId { get; init; }
    public bool CanRate { get; init; }
    public ProductRatingDto? ExistingRating { get; init; }
}

public sealed class CreateSellerReviewDto
{
    public int? OrderId { get; init; }
    public Guid? SellerId { get; init; }
    public int? Rating { get; init; }
    public string? Comment { get; init; }
}

public sealed class SellerReviewDto
{
    public int Id { get; init; }
    public int OrderId { get; init; }
    public Guid SellerId { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAt { get; init; }
}
