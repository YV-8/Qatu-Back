using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Models;

public sealed class SellerDashboardSnapshot
{
    public required Guid SellerId { get; init; }
    public required string StoreName { get; init; }
    public SellerStatus SellerStatus { get; init; }
    public required IReadOnlyDictionary<ProductStatus, int> CountsByStatus { get; init; }
    public required IReadOnlyCollection<SellerStockItem> LowStock { get; init; }
    public required IReadOnlyCollection<SellerStockItem> OutOfStock { get; init; }
}

public sealed class SellerStockItem
{
    public int ProductId { get; init; }
    public required string Name { get; init; }
    public int StockQuantity { get; init; }
}
