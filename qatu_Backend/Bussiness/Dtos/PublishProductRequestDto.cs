using System.Text.Json;
using System.Text.Json.Serialization;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class PublishProductRequestDto
{
    private string? _name;
    private int? _stockQuantity;

    public string? Name
    {
        get => _name;
        init => _name = value;
    }

    public string? Description { get; init; }

    public decimal? Price { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; init; }

    public int? StockQuantity
    {
        get => _stockQuantity;
        init => _stockQuantity = value;
    }

    public IReadOnlyCollection<int>? CategoryIds { get; init; }

    public IReadOnlyCollection<ProductImageInputDto>? Images { get; init; }

}

public sealed class ProductImageInputDto
{
    public string? Url { get; init; }
    public int DisplayOrder { get; init; }
}
