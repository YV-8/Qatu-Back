namespace qatu_Backend.Bussiness.Dtos;

public sealed class ProductUpdateResponseDto
{
    public int ProductId { get; init; }
    public string? Message { get; init; }
    public DateTime UpdatedAt { get; init; }
}
