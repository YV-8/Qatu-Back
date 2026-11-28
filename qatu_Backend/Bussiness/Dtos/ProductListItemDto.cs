namespace qatu_Backend.Bussiness.Dtos;

public sealed record RatingSummaryDto(double? Average, int Count);

public sealed class ProductListItemDto
{
    public int ProductId { get; init; }
    public Guid SellerId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public string Currency { get; init; } = "USD";
    public int StockQuantity { get; init; }
    public string? MainImageUrl { get; init; }
    public required IReadOnlyCollection<CategoryDto> Tags { get; init; }
    public double AverageRating { get; init; }
    public int RatingCount { get; init; }
    public RatingSummaryDto Rating { get; init; } = new(null, 0);
}
