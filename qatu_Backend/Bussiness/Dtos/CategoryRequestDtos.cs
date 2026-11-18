using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Dtos;

/// <summary>Request body for creating a category.</summary>
public sealed record CreateCategoryRequestDto
{
    [Required]
    [StringLength(100)]
    [RegularExpression(@"string")]
    [RegularExpression("string")]
    public required string Name { get; init; }
}

/// <summary>Request body for updating a category.</summary>
public sealed record UpdateCategoryRequestDto
{
    [Required]
    [StringLength(100)]
    [RegularExpression(@"string")]
    [RegularExpression("string*")]
    public required string Name { get; init; }
}
