using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.DataAccess.Repositories;

public sealed class OrderHistoryRepository(ApplicationDbContext db) : IOrderHistoryRepository
{
    public IQueryable<Order> GetOrders() => db.Orders.AsNoTracking();
}
