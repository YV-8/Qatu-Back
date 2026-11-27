using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IOrderService
{
    Task<BuyerOrderHistoryResponseDto> GetHistoryAsync(
        Guid buyerId,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);

    Task<OrderResponseDto> CreateAsync(
        Guid buyerId,
        string? idempotencyKey,
        CreateOrderRequestDto request,
        CancellationToken cancellationToken = default);

    Task<OrderResponseDto> CreateAndPayAsync(
        Guid buyerId,
        string? idempotencyKey,
        CreateOrderRequestDto request,
        CancellationToken cancellationToken = default);

    Task<OrderResponseDto?> GetByIdAsync(
        int orderId,
        Guid buyerId,
        CancellationToken cancellationToken = default);

    Task<OrderResponseDto?> PaymentAsync(
        int orderId,
        Guid buyerId,
        CancellationToken cancellationToken = default);
}
