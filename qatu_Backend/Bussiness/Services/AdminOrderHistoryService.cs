using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class AdminOrderHistoryService(IOrderHistoryRepository repository) : IAdminOrderHistoryService
{
    public IQueryable<OrderHistoryResponse> GetHistory() =>
        repository.GetOrders()
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.OrderId)
            .Select(order => new OrderHistoryResponse
            {
                OrderId = order.OrderId,
                BuyerId = order.BuyerId,
                Status = order.Status,
                TotalAmount = order.TotalAmount,
                CreatedAt = (DateTimeOffset)order.CreatedAt,
                UpdatedAt = (DateTimeOffset)order.UpdatedAt,
                Items = order.Items.Select(item => new OrderItemResponseDto(
                    item.ProductId,
                    item.ProductName,
                    item.Quantity,
                    item.UnitPrice,
                    item.Currency)).ToList()
            });
}
