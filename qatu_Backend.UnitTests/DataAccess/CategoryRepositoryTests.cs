using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class CategoryRepositoryTests
{
    [Fact]
    public async Task CrudOperations_PersistCategoryChanges()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new ApplicationDbContext(options);
        var repository = new CategoryRepository(context);

        var category = await repository.CreateAsync(new Category { Name = "Bebidas" });

        var savedCategory = await repository.GetByIdAsync(category.CategoryId);
        Assert.NotNull(savedCategory);
        Assert.Equal("Bebidas", savedCategory.Name);

        savedCategory.Name = "Infusiones";
        await repository.Update(savedCategory);
        await repository.SaveChangesAsync();

        context.ChangeTracker.Clear();
        var updatedCategory = await repository.GetByNameAsync("Infusiones");
        Assert.NotNull(updatedCategory);
        Assert.Equal(category.CategoryId, updatedCategory.CategoryId);

        await repository.Remove(updatedCategory);
        await repository.SaveChangesAsync();

        Assert.Null(await repository.GetByIdAsync(category.CategoryId));
    }

    [Fact]
    public async Task GetAllOrderedAsync_ReturnsCategoriesSortedByName()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ApplicationDbContext(options);
        context.Categories.AddRange(
            new Category { Name = "Textiles" },
            new Category { Name = "Accesorios" },
            new Category { Name = "Bebidas" });
        await context.SaveChangesAsync();
        var repository = new CategoryRepository(context);

        var result = await repository.GetAllOrderedAsync();

        Assert.Equal(
            new[] { "Accesorios", "Bebidas", "Textiles" },
            result.Select(category => category.Name));
    }
}
