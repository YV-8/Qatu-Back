using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;

    public CategoryService(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;
    }

    public async Task<IReadOnlyCollection<CategoryDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var categories = await _categoryRepository.GetAllOrderedAsync(cancellationToken);

        return categories
            .Select(category => new CategoryDto
            {
                CategoryId = category.CategoryId,
                Name = category.Name
            })
            .ToList();
    }
}
