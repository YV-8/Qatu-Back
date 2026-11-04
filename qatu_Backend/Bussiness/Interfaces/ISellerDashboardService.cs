using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ISellerDashboardService
{
    Task<SellerDashboardDto> GetAsync(
        string externalIdentityId,
        CancellationToken cancellationToken = default);
}
