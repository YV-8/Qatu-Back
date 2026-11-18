using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class CategoryServiceTests
{
    [Theory]
    [InlineData(" aRTESANÍAS ", "Artesanías")]
    [InlineData("HOGAR Y COCINA", "Hogar y cocina")]
    [InlineData("áRBOLES", "Árboles")]
    [InlineData("true", "True")]
    public async Task CreateAsync_NormalizesBeforeLookupAndPersistence(string input, string expected)
    {
        var repository = new CategoryRepositoryStub();
        var service = new CategoryService(repository);

        var result = await service.CreateAsync(new CreateCategoryRequestDto { Name = input });

        Assert.Equal(expected, repository.LookupName);
        Assert.Equal(expected, repository.Created!.Name);
        Assert.NotNull(result);
        Assert.Equal(expected, result.Name);
    }

    [Fact]
    public async Task CreateAsync_WhenNameExists_RejectsWithoutInserting()
    {
        var repository = new CategoryRepositoryStub
        {
            Existing = new Category { CategoryId = 1, Name = "Crafts" }
        };
        var service = new CategoryService(repository);

        var result = await service.CreateAsync(new CreateCategoryRequestDto { Name = " cRAFTS " });

        Assert.Null(result);

        Assert.Equal("Crafts", repository.LookupName);
        Assert.Null(repository.Created);
    }

    private sealed class CategoryRepositoryStub : ICategoryRepository
    {
        public Category? Existing { get; init; }
        public Category? Created { get; private set; }
        public string? LookupName { get; private set; }

        public Task<Category?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        {
            LookupName = name;
            return Task.FromResult(Existing);
        }

        public Task<Category> CreateAsync(Category category, CancellationToken cancellationToken = default)
        {
            Created = category;
            category.CategoryId = 1;
            return Task.FromResult(category);
        }

        public Task<IReadOnlyCollection<Category>> GetAllOrderedAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Category>>(Array.Empty<Category>());
    }
}
