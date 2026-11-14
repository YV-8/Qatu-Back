using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class UsersControllerTests
{
    [Fact]
    public async Task List_ReturnsUsersWithLowercaseRolesAndMeta()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.List(
            role: null,
            q: null,
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<UserPageDto>(ok.Value);
        Assert.Equal(3, page.Meta.Total);
        Assert.Contains(page.Data, user => user.Role == "admin");
        Assert.Contains(page.Data, user => user.Role == "buyer");
        Assert.Contains(page.Data, user => user.Role == "seller");
    }

    [Fact]
    public async Task List_WithNameQuery_FiltersByDisplayName()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.List(
            role: null,
            q: "ana",
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<UserPageDto>(ok.Value);
        var single = Assert.Single(page.Data);
        Assert.Equal("Ana Torres", single.Name);
        Assert.Equal(1, page.Meta.Total);
    }

    [Fact]
    public async Task List_WithRoleFilter_ReturnsOnlyThatRole()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.List(
            role: "admin",
            q: null,
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<UserPageDto>(ok.Value);
        var single = Assert.Single(page.Data);
        Assert.Equal("admin", single.Role);
    }

    [Fact]
    public async Task Get_WhenUserExists_ReturnsUser()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);
        var userId = database.Users.First(user => user.DisplayName == "Ana Torres").UserId;

        var result = await controller.GetUser(userId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var user = Assert.IsType<UserDto>(ok.Value);
        Assert.Equal("Ana Torres", user.Name);
        Assert.Equal("buyer", user.Role);
    }

    [Fact]
    public async Task Get_WhenUserIsUnknown_ReturnsNotFound()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.GetUser(Guid.NewGuid(), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("USER_NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task Update_WithValidRole_ChangesRoleAndPersists()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);
        var userId = database.Users.First(user => user.DisplayName == "Ana Torres").UserId;

        var result = await controller.UpdateUser(
            userId,
            new UpdateUserRequestDto { Role = "admin" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var user = Assert.IsType<UserDto>(ok.Value);
        Assert.Equal("admin", user.Role);

        var reloaded = await database.Users.AsNoTracking()
            .SingleAsync(u => u.UserId == userId);
        Assert.Equal(UserRole.Admin, reloaded.Role);
    }

    [Fact]
    public async Task Update_WithUnknownRole_ReturnsBadRequest()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);
        var userId = database.Users.First().UserId;

        var result = await controller.UpdateUser(
            userId,
            new UpdateUserRequestDto { Role = "superuser" },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("INVALID_ROLE", error.Code);
    }

    [Fact]
    public async Task Update_WhenUserIsUnknown_ReturnsNotFound()
    {
        await using var database = CreateDatabase();
        var controller = CreateController(database);

        var result = await controller.UpdateUser(
            Guid.NewGuid(),
            new UpdateUserRequestDto { Role = "seller" },
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(notFound.Value);
        Assert.Equal("USER_NOT_FOUND", error.Code);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"users-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);
        database.Users.AddRange(
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-admin",
                DisplayName = "Site Admin",
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-3)
            },
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-ana",
                DisplayName = "Ana Torres",
                Role = UserRole.Buyer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-2)
            },
            new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = "sub-seller",
                DisplayName = "Seller Sam",
                Role = UserRole.Seller,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            });
        database.SaveChanges();
        return database;
    }

    private static UsersController CreateController(ApplicationDbContext database) =>
        new(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
}
