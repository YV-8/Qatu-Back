using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace qatu_Backend.Bussiness.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;

    public CategoryService(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;
    }

    public async Task<CategoryDto?> CreateAsync(
        CreateCategoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var text = (request.Name ?? string.Empty).Trim().ToLowerInvariant();
        var first = text.Length == 0 ? string.Empty : StringInfo.GetNextTextElement(text);
        var name = first.ToUpperInvariant() + text[first.Length..];
        var normalizedRequest = new CreateCategoryRequestDto { Name = name };
        Validator.ValidateObject(normalizedRequest, new ValidationContext(normalizedRequest), validateAllProperties: true);
        var existing = await _categoryRepository.GetByNameAsync(name, cancellationToken);
        if (existing is not null)
        {
            return null;
        }

        var category = await _categoryRepository.CreateAsync(
            new Category { Name = name }, cancellationToken);

        return new CategoryDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name
        };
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
