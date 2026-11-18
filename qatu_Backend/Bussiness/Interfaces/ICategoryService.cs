using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyCollection<CategoryDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<CategoryDto?> GetByIdAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<CategoryDto> CreateAsync(
        string name,
        CancellationToken cancellationToken = default);

    Task<CategoryDto?> UpdateAsync(
        int categoryId,
        string name,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        int categoryId,
        CancellationToken cancellationToken = default);
}
