namespace qatu_Backend.Bussiness.Dtos;

public sealed record ChangeProductStatusRequestDto(string? Status);

public sealed class SellerProductListItemDto
{
    public int ProductId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string Currency { get; init; } = "USD";
    public int StockQuantity { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? MainImageUrl { get; init; }
    public IReadOnlyCollection<CategoryDto> Categories { get; init; } = Array.Empty<CategoryDto>();
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}