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

    public int? StockQuantity
    {
        get => _stockQuantity;
        init => _stockQuantity = value;
    }

    public IReadOnlyCollection<int>? CategoryIds { get; init; }

    public IReadOnlyCollection<string>? Images { get; init; }

}
