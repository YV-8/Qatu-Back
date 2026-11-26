using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces;

public interface IOrderHistoryRepository
{
    IQueryable<Order> GetOrders();
}
