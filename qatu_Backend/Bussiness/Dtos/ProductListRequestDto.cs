using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class ProductListRequestDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    [Range(1, int.MaxValue)]
    public int? CategoryId { get; init; }
    public string? Q { get; set; }
}
