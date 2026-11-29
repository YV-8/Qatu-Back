using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Dtos;

/// <summary>Payload for creating an order and simulating payment.</summary>
public sealed record CreateOrderRequestDto
{
    /// <summary>Products and quantities to purchase. Do not combine with the legacy single-product fields.</summary>
    public IReadOnlyList<CreateOrderItemRequestDto?>? Items { get; init; }

    /// <summary>Legacy single-product identifier, used only when items is omitted.</summary>
    [Range(1, int.MaxValue)]
    public int? ProductId { get; init; }

    /// <summary>Legacy single-product quantity, used only when items is omitted.</summary>
    [Range(1, int.MaxValue)]
    public int? Quantity { get; init; }
}

/// <summary>Identifier and quantity of a product to purchase.</summary>
public sealed record CreateOrderItemRequestDto
{
    /// <summary>Identifier of the product to purchase.</summary>
    [Range(1, int.MaxValue)]
    public required int ProductId { get; init; }

    /// <summary>Number of units to purchase.</summary>
    [Range(1, int.MaxValue)]
    public required int Quantity { get; init; }
}

/// <summary>Represents a product snapshot saved on an order.</summary>
public sealed record OrderItemResponseDto(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    string Currency);

/// <summary>Represents an order owned by the authenticated buyer.</summary>
public sealed record OrderResponseDto(
    int OrderId,
    string Status,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<OrderItemResponseDto> Items,
    DateTimeOffset CreatedAt);

/// <summary>A page of the authenticated buyer's orders, newest first.</summary>
public sealed record BuyerOrderHistoryResponseDto(
    IReadOnlyList<OrderResponseDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>Purchase failure, including current stock when availability prevents checkout.</summary>
public sealed record OrderErrorDto(
    string Code,
    string Message,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? ProductId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? AvailableQuantity = null);

