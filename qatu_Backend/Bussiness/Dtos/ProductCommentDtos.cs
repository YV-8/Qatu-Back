namespace qatu_Backend.Bussiness.Dtos;

public sealed record CreateProductCommentRequestDto(
    string? Body,
    int? Rating = null);

public sealed record ProductCommentAuthorDto(
    Guid Id,
    string Name);

public sealed record ProductCommentResponseDto(
    int Id,
    int ProductId,
    ProductCommentAuthorDto Author,
    string Body,
    int Rating,
    DateTime CreatedAt);


public sealed record ProductCommentsPageResponseDto(
    IReadOnlyList<ProductCommentResponseDto> Data,
    int Page,
    int Limit,
    int Total);
