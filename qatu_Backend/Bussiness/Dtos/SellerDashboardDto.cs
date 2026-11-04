namespace qatu_Backend.Bussiness.Dtos;

public sealed class SellerDashboardDto
{
    public required StoreSummaryDto Store { get; init; }
    public required ProductCountsDto ProductCounts { get; init; }
    public required IReadOnlyCollection<LowStockProductDto> LowStock { get; init; }
    public required IReadOnlyCollection<OutOfStockProductDto> OutOfStock { get; init; }
}

public sealed class StoreSummaryDto
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
}

public sealed class ProductCountsDto
{
    public int Draft { get; init; }
    public int Published { get; init; }

    /// El contrato llama "unpublished" al estado Archived del dominio.
    public int Unpublished { get; init; }
    public int Withdrawn { get; init; }
}

public sealed class LowStockProductDto
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required int Quantity { get; init; }
}

public sealed class OutOfStockProductDto
{
    public int Id { get; init; }
    public required string Name { get; init; }
}
