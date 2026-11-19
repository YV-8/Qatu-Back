using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Entities;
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
            .Select(ToDto)
            .ToList();
    }

    public async Task<CategoryDto?> GetByIdAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(categoryId, cancellationToken);
        return category is null ? null : ToDto(category);
    }

    public async Task<CategoryDto?> UpdateAsync(
        int categoryId,
        UpdateCategoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalizedName = NormalizeName(request.Name);
        var normalizedRequest = new UpdateCategoryRequestDto { Name = normalizedName };
        Validator.ValidateObject(
            normalizedRequest,
            new ValidationContext(normalizedRequest),
            validateAllProperties: true);

        var category = await _categoryRepository.GetByIdAsync(categoryId, cancellationToken);
        if (category is null)
        {
            return null;
        }

        var existing = await _categoryRepository.GetByNameAsync(
            normalizedName,
            cancellationToken);
        if (existing is not null && existing.CategoryId != categoryId)
        {
            return null;
        }

        category.Name = normalizedName;
        await _categoryRepository.Update(category);
        await _categoryRepository.SaveChangesAsync(cancellationToken);

        return ToDto(category);
    }

    public async Task<bool> DeleteAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(categoryId, cancellationToken);
        if (category is null)
        {
            return false;
        }

        await _categoryRepository.Remove(category);
        await _categoryRepository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CategoryDto ToDto(Category category) =>
        new()
        {
            CategoryId = category.CategoryId,
            Name = category.Name
        };

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var text = name.Trim().ToLowerInvariant();
        var first = StringInfo.GetNextTextElement(text);
        return first.ToUpperInvariant() + text[first.Length..];
    }
}
