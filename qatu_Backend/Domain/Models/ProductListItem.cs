namespace qatu_Backend.Domain.Models;

public sealed class ProductListItem
{
    public int ProductId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public int StockQuantity { get; init; }
    public string? MainImageUrl { get; init; }
    public required IReadOnlyCollection<ProductListCategory> Tags { get; init; }
    public double AverageRating { get; init; }
    public int RatingCount { get; init; }
}

public sealed class ProductListCategory
{
    public int CategoryId { get; init; }
    public required string Name { get; init; }
}
