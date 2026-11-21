using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Domain.Enums;
namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductService
{
    IQueryable<ProductListItemDto> GetPublishedProducts();

    IQueryable<ProductListItemDto> GetPublishedProducts(string? sort) =>
        GetPublishedProducts();

    Task<ProductDetailsDto?> GetDetailsAsync(
        int productId,
        CancellationToken cancellationToken = default);

    Task<ProductStatusResponseDto> CreateAsync(
        PublishProductRequestDto request, CancellationToken cancellationToken = default);
    
    Task<IQueryable<SellerProductListItemDto>> GetSellerProductsAsync(
        CancellationToken cancellationToken = default);

    Task<ProductUpdateResponseDto> UpdateProductInfoAsync(
        int productId,
        UpdateProductInfoRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProductUpdateResponseDto> UpdateProductStatusAsync(
        int productId,
        UpdateProductStatusRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProductStockResponseDto> AdjustStockAsync(
        int productId,
        int adjustment,
        CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
