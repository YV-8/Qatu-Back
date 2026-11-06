using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Domain.Enums;
namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductService
{
    IQueryable<ProductListItemDto> GetPublishedProducts();

    Task<PagedResultDto<ProductListItemDto>> GetPagedAsync(
        ProductListRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProductDetailsDto?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

    Task<ProductStatusResponseDto> CreateAsync(
        PublishProductRequestDto request, CancellationToken cancellationToken = default);
    
    Task<IReadOnlyCollection<SellerProductListItemDto>> GetSellerProductsAsync(
        ProductStatus? status, CancellationToken cancellationToken = default);

    Task<ProductUpdateResponseDto> UpdateProductInfoAsync(
        int productId,
        UpdateProductInfoRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProductUpdateResponseDto> UpdateProductStatusAsync(
        int productId,
        UpdateProductStatusRequestDto request,
        CancellationToken cancellationToken = default);
}
