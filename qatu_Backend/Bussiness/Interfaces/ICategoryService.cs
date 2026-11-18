using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyCollection<CategoryDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<CategoryDto?> CreateAsync(
        CreateCategoryRequestDto request,
        CancellationToken cancellationToken = default);
}
