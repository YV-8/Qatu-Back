using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class ProductListRequestDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    [Range(1, int.MaxValue)]
    public int? CategoryId { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? MinPrice { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? MaxPrice { get; init; }

    [FromQuery(Name = "q")]
    public string? Q { get; set; }
}

