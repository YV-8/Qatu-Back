using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class CreateCategoryRequestDto
{
    [Required]
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;
}
