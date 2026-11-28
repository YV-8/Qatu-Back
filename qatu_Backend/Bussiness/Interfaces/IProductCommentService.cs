using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductCommentService
{
    Task<ProductCommentsPageResponseDto> GetByProductAsync(
        int productId,
        int page = 1,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<ProductCommentResponseDto> CreateAsync(
        int productId,
        Guid buyerId,
        string buyerName,
        CreateProductCommentRequestDto request,
        CancellationToken cancellationToken = default);
}

