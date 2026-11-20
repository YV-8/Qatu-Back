using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Api;

public sealed class CategoryControllerTests
{
    [Fact]
    public async Task GetCategories_ReturnsCategoriesOrderedByName()
    {
        await using var context = CreateContext();
        context.Categories.AddRange(
            new Domain.Entities.Category { Name = "Textiles" },
            new Domain.Entities.Category { Name = "Accesorios" },
            new Domain.Entities.Category { Name = "Bebidas" });
        await context.SaveChangesAsync();
        var controller = CreateController(context);

        var result = await controller.GetCategories(CancellationToken.None);

        var categories = Assert.IsAssignableFrom<IReadOnlyCollection<CategoryDto>>(
            Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(
            new[] { "Accesorios", "Bebidas", "Textiles" },
            categories.Select(category => category.Name));
    }

    [Fact]
    public async Task CrudEndpoints_ReturnExpectedHttpResults()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);

        var createResult = await controller.CreateCategory(
            new CreateCategoryRequestDto { Name = "Bebidas" },
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(createResult.Result);
        var category = Assert.IsType<CategoryDto>(created.Value);
        Assert.Equal(nameof(CategoryController.GetCategoryById), created.ActionName);
        Assert.Equal(category.CategoryId, created.RouteValues!["categoryId"]);

        var duplicateCreateResult = await controller.CreateCategory(
            new CreateCategoryRequestDto { Name = "bebidas" },
            CancellationToken.None);
        var createConflict = Assert.IsType<ConflictObjectResult>(duplicateCreateResult.Result);
        Assert.Equal(
            "CATEGORY_ALREADY_EXISTS",
            Assert.IsType<ApiErrorDto>(createConflict.Value).Code);

        var getResult = await controller.GetCategoryById(
            category.CategoryId,
            CancellationToken.None);
        Assert.Equal(category.CategoryId, Assert.IsType<CategoryDto>(
            Assert.IsType<OkObjectResult>(getResult.Result).Value).CategoryId);

        await controller.CreateCategory(
            new CreateCategoryRequestDto { Name = "Accesorios" },
            CancellationToken.None);
        var duplicateUpdateResult = await controller.UpdateCategory(
            category.CategoryId,
            new UpdateCategoryRequestDto { Name = "ACCESORIOS" },
            CancellationToken.None);
        var updateConflict = Assert.IsType<ConflictObjectResult>(duplicateUpdateResult.Result);
        Assert.Equal(
            "CATEGORY_ALREADY_EXISTS",
            Assert.IsType<ApiErrorDto>(updateConflict.Value).Code);

        var updateResult = await controller.UpdateCategory(
            category.CategoryId,
            new UpdateCategoryRequestDto { Name = "Infusiones" },
            CancellationToken.None);
        Assert.Equal("Infusiones", Assert.IsType<CategoryDto>(
            Assert.IsType<OkObjectResult>(updateResult.Result).Value).Name);

        Assert.IsType<NoContentResult>(await controller.DeleteCategory(
            category.CategoryId,
            CancellationToken.None));

        var missingResult = await controller.GetCategoryById(
            category.CategoryId,
            CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(missingResult.Result);
    }

    [Fact]
    public async Task UpdateCategory_WhenCategoryDoesNotExist_ReturnsNotFound()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);

        var result = await controller.UpdateCategory(
            404,
            new UpdateCategoryRequestDto { Name = "Hogar" },
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal(
            "CATEGORY_NOT_FOUND",
            Assert.IsType<ApiErrorDto>(notFound.Value).Code);
    }

    [Fact]
    public async Task DeleteCategory_WhenCategoryDoesNotExist_ReturnsNotFound()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);

        var result = await controller.DeleteCategory(404, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal(
            "CATEGORY_NOT_FOUND",
            Assert.IsType<ApiErrorDto>(notFound.Value).Code);
    }

    [Fact]
    public void WriteEndpoints_RequireAdminRole()
    {
        AssertAdmin(nameof(CategoryController.CreateCategory));
        AssertAdmin(nameof(CategoryController.UpdateCategory));
        AssertAdmin(nameof(CategoryController.DeleteCategory));
    }

    private static void AssertAdmin(string methodName)
    {
        var method = typeof(CategoryController).GetMethod(methodName);
        Assert.NotNull(method);
        var attribute = method.GetCustomAttribute<AuthorizeRolesAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal(new[] { AppRole.Admin }, attribute.RequiredRoles);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static CategoryController CreateController(ApplicationDbContext context) =>
        new(new CategoryService(new CategoryRepository(context)))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
}
