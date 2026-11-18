using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class CategoryServiceTests
{
    [Fact]
    public async Task CrudOperations_PersistAndReturnCategoryData()
    {
        using var context = CreateContext();
        var service = new CategoryService(new CategoryRepository(context));

        var created = await service.CreateAsync("  Bebidas  ");

        Assert.True(created.CategoryId > 0);
        Assert.Equal("Bebidas", created.Name);
        var byId = await service.GetByIdAsync(created.CategoryId);
        Assert.NotNull(byId);
        Assert.Equal(created.CategoryId, byId.CategoryId);
        Assert.Equal(created.Name, Assert.Single(await service.GetAllAsync()).Name);

        var updated = await service.UpdateAsync(created.CategoryId, "Infusiones");

        Assert.NotNull(updated);
        Assert.Equal("Infusiones", updated.Name);
        Assert.True(await service.DeleteAsync(created.CategoryId));
        Assert.Null(await service.GetByIdAsync(created.CategoryId));
        Assert.False(await service.DeleteAsync(created.CategoryId));
    }

    [Fact]
    public async Task UpdateAsync_ReturnsNullWhenCategoryDoesNotExist()
    {
        using var context = CreateContext();
        var service = new CategoryService(new CategoryRepository(context));

        Assert.Null(await service.UpdateAsync(999, "Infusiones"));
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }
}
