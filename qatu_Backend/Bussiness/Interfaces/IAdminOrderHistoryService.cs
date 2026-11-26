using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IAdminOrderHistoryService
{
    IQueryable<OrderHistoryResponse> GetHistory();
}
