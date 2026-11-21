using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Dtos;

/// <summary>Payload for creating and simulating payment for an order for one product.</summary>
public sealed record CreateOrderRequestDto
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
