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

    [Fact]
    public async Task UpdateAsync_NormalizesNameBeforePersistence()
    {
        var repository = new CategoryRepositoryStub
        {
            Current = new Category { CategoryId = 1, Name = "Crafts" }
        };
        var service = new CategoryService(repository);

        var result = await service.UpdateAsync(
            1,
            new UpdateCategoryRequestDto { Name = " hOGAR Y COCINA " });

        Assert.NotNull(result);
        Assert.Equal("Hogar y cocina", result.Name);
        Assert.Equal("Hogar y cocina", repository.Current.Name);
    }

    [Fact]
    public async Task UpdateAsync_WhenNameBelongsToAnotherCategory_RejectsWithoutChangingCategory()
    {
        var repository = new CategoryRepositoryStub
        {
            Current = new Category { CategoryId = 1, Name = "Crafts" },
            Existing = new Category { CategoryId = 2, Name = "Gifts" }
        };
        var service = new CategoryService(repository);

        var result = await service.UpdateAsync(
            1,
            new UpdateCategoryRequestDto { Name = "Gifts" });

        Assert.Null(result);
        Assert.Equal("Crafts", repository.Current.Name);
    }

    [Fact]
    public async Task GetAllAsync_MapsRepositoryCategoriesToDtos()
    {
        var repository = new CategoryRepositoryStub
        {
            Categories =
            [
                new Category { CategoryId = 2, Name = "Bebidas" },
                new Category { CategoryId = 1, Name = "Accesorios" }
            ]
        };
        var service = new CategoryService(repository);

        var result = await service.GetAllAsync();

        Assert.Collection(
            result,
            category =>
            {
                Assert.Equal(2, category.CategoryId);
                Assert.Equal("Bebidas", category.Name);
            },
            category =>
            {
                Assert.Equal(1, category.CategoryId);
                Assert.Equal("Accesorios", category.Name);
            });
    }

    [Fact]
    public async Task GetByIdAsync_WhenCategoryExists_ReturnsDto()
    {
        var repository = new CategoryRepositoryStub
        {
            Current = new Category { CategoryId = 7, Name = "Hogar" }
        };
        var service = new CategoryService(repository);

        var result = await service.GetByIdAsync(7);

        Assert.NotNull(result);
        Assert.Equal(7, result.CategoryId);
        Assert.Equal("Hogar", result.Name);
    }

    [Fact]
    public async Task GetByIdAsync_WhenCategoryDoesNotExist_ReturnsNull()
    {
        var service = new CategoryService(new CategoryRepositoryStub());

        var result = await service.GetByIdAsync(404);

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_WhenCategoryExists_RemovesAndSaves()
    {
        var category = new Category { CategoryId = 1, Name = "Hogar" };
        var repository = new CategoryRepositoryStub { Current = category };
        var service = new CategoryService(repository);

        var result = await service.DeleteAsync(category.CategoryId);

        Assert.True(result);
        Assert.Same(category, repository.Removed);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task DeleteAsync_WhenCategoryDoesNotExist_ReturnsFalseWithoutSaving()
    {
        var repository = new CategoryRepositoryStub();
        var service = new CategoryService(repository);

        var result = await service.DeleteAsync(404);

        Assert.False(result);
        Assert.Null(repository.Removed);
        Assert.Equal(0, repository.SaveChangesCallCount);
    }

    private sealed class CategoryRepositoryStub : ICategoryRepository
    {
        public Category? Existing { get; init; }
        public Category? Current { get; init; }
        public Category? Created { get; private set; }
        public Category? Removed { get; private set; }
        public string? LookupName { get; private set; }
        public int SaveChangesCallCount { get; private set; }
        public IReadOnlyCollection<Category> Categories { get; init; } = [];

        public Task<Category?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Current?.CategoryId == id ? Current : null);

        public Task<bool> ExistsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Current?.CategoryId == id);

        public Task<Category?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        {
            LookupName = name;
            return Task.FromResult(Existing);
        }

        public Task<Category> AddAsync(
            Category category,
            CancellationToken cancellationToken = default)
        {
            Created = category;
            category.CategoryId = 1;
            return Task.FromResult(category);
        }

        public Task<Category> CreateAsync(Category category, CancellationToken cancellationToken = default)
        {
            Created = category;
            category.CategoryId = 1;
            return Task.FromResult(category);
        }

        public Task<IReadOnlyCollection<Category>> GetAllOrderedAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Categories);

        public Task Update(Category entity) => Task.CompletedTask;

        public Task Remove(Category entity)
        {
            Removed = entity;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.CompletedTask;
        }
    }
}
