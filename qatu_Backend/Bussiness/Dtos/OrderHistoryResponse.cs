using System.Text.Json.Serialization;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Dtos;

/// <summary>Order and item snapshots available to administrators.</summary>
public sealed record OrderHistoryResponse
{
    public int OrderId { get; init; }
    public Guid BuyerId { get; init; }
    [JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))]
    public OrderStatus Status { get; init; }
    public decimal TotalAmount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<OrderItemResponseDto> Items { get; init; } = [];
}

/// <summary>OData order results and the optional number of matching orders.</summary>
public sealed record OrderHistoryPageResponse(
    IReadOnlyList<OrderHistoryResponse> Value,
    [property: JsonPropertyName("@odata.count")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Count);
