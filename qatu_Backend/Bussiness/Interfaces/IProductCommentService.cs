using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductCommentService
{
    Task<IReadOnlyList<ProductCommentResponseDto>> GetByProductAsync(
        int productId,
        CancellationToken cancellationToken = default);

    Task<ProductCommentResponseDto> CreateAsync(
        int productId,
        Guid buyerId,
        string buyerName,
        CreateProductCommentRequestDto request,
        CancellationToken cancellationToken = default);
}

