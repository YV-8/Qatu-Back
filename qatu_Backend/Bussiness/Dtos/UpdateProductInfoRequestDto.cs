namespace qatu_Backend.Bussiness.Dtos;

public sealed class UpdateProductInfoRequestDto
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public decimal? Price { get; init; }
    public string? Currency { get; init; }
    public int? StockQuantity { get; init; }
    public IReadOnlyCollection<int>? CategoryIds { get; init; }
    public IReadOnlyCollection<ProductImageInputDto>? Images { get; init; }
}
