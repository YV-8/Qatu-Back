using System.Text.Json;
using System.Text.Json.Serialization;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class UpdateProductInfoRequestDto
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public decimal? Price { get; init; }
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; init; }
    public int? StockQuantity { get; init; }
    public IReadOnlyCollection<int>? CategoryIds { get; init; }
    public IReadOnlyCollection<ProductImageInputDto>? Images { get; init; }
}
