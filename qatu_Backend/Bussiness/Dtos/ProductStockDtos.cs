namespace qatu_Backend.Bussiness.Dtos;

public sealed record AdjustProductStockRequestDto(int Adjustment);

public sealed record ProductStockResponseDto(
    int ProductId,
    int StockQuantity,
    string Status);

