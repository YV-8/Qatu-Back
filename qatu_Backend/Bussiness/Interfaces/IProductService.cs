using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductService
{
    Task<PagedResultDto<ProductListItemDto>> GetPagedAsync(
        ProductListRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProductDetailsDto?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

}
