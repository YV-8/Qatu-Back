namespace qatu_Backend.Bussiness.Dtos;

public sealed class ProductDetailsDto
{
    public int ProductId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public string Currency { get; init; } = "USD";
    public int StockQuantity { get; init; }
    public required SellerSummaryDto Seller { get; init; }
    public required IReadOnlyCollection<CategoryDto> Categories { get; init; }
    public required IReadOnlyCollection<ProductImageDto> Images { get; init; }
    public double AverageRating { get; init; }
    public int RatingCount { get; init; }
    public RatingSummaryDto Rating { get; init; } = new(null, 0);
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

public sealed class ProductImageDto
{
    public Guid ProductImageId { get; init; }
    public required string Url { get; init; }
    public int DisplayOrder { get; init; }
}

public sealed class CategoryDto
{
    public int CategoryId { get; init; }
    public required string Name { get; init; }
}

public sealed class SellerSummaryDto
{
    public Guid SellerId { get; init; }
    public required string DisplayName { get; init; }
    public RatingSummaryDto Rating { get; init; } = new(null, 0);
}
