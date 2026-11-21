using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class SellerRequestsControllerTests
{
    [Fact]
    public async Task Mine_ReturnsOnlyAuthenticatedUsersRequest()
    {
        await using var database = await CreateDatabaseAsync();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("sub", "sub-older")],
                "Test"))
        };
        var resolver = new CallerResolver(
            new HttpContextAccessor { HttpContext = httpContext },
            new UserRepository(database));
        var controller = new SellerRequestsController(
            database,
            resolver,
            new SellerRequestService(database))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };

        var result = await controller.Mine(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var request = Assert.IsType<SellerRequestDto>(ok.Value);
        Assert.Equal("Older Requester", request.UserName);
        Assert.Equal("PENDING", request.Status);
    }

    [Fact]
    public async Task List_ReturnsNewestFirstWithUppercaseStatusAndMeta()
    {
        await using var database = await CreateDatabaseAsync();
        var controller = CreateController(database);

        var result = await controller.List(
            status: null,
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<SellerRequestPageDto>(ok.Value);
        Assert.Equal(2, page.Meta.Total);
        Assert.Equal(2, page.Data.Count);

        var newest = page.Data.First();
        Assert.Equal("Newer Requester", newest.UserName);
        Assert.Equal("APPROVED", newest.Status);

        Assert.Contains(page.Data, request => request.Status == "PENDING");
    }

    [Fact]
    public async Task List_WithStatusFilter_ReturnsOnlyMatchingRequests()
    {
        await using var database = await CreateDatabaseAsync();
        var controller = CreateController(database);

        var result = await controller.List(
            status: "pending",
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<SellerRequestPageDto>(ok.Value);
        var single = Assert.Single(page.Data);
        Assert.Equal("PENDING", single.Status);
        Assert.Equal(1, page.Meta.Total);
    }

    [Fact]
    public async Task List_WithDeniedFilter_ReturnsRejectedRequestsAsDenied()
    {
        await using var database = await CreateDatabaseAsync();
        var rejectedUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "sub-denied",
            DisplayName = "Denied Requester",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        database.Users.Add(rejectedUser);
        database.SellerRequests.Add(new SellerRequest
        {
            UserId = rejectedUser.UserId,
            User = rejectedUser,
            Description = "Rejected request",
            Status = SellerRequestStatus.Rejected,
            CreatedAt = DateTime.UtcNow
        });
        await database.SaveChangesAsync();

        var controller = CreateController(database);
        var result = await controller.List(
            status: "DENIED",
            page: 1,
            limit: 20,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<SellerRequestPageDto>(ok.Value);
        var single = Assert.Single(page.Data);
        Assert.Equal("DENIED", single.Status);
        Assert.Equal("Denied Requester", single.UserName);
    }

    [Fact]
    public async Task List_WithInvalidStatus_ReturnsBadRequest()
    {
        await using var database = await CreateDatabaseAsync();
        var controller = CreateController(database);

        var result = await controller.List(
            status: "NOT_A_STATUS",
            page: 1,
            limit: 20,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(badRequest.Value);
        Assert.Equal("INVALID_STATUS_FILTER", error.Code);
    }

    private static async Task<ApplicationDbContext> CreateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"seller-requests-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);

        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "sub-older",
            DisplayName = "Older Requester",
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-2)
        };
        var approver = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "sub-newer",
            DisplayName = "Newer Requester",
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };

        database.Users.AddRange(buyer, approver);
        database.SellerRequests.AddRange(
            new SellerRequest
            {
                UserId = buyer.UserId,
                User = buyer,
                Description = "Quiero vender",
                Status = SellerRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow.AddDays(-2)
            },
            new SellerRequest
            {
                UserId = approver.UserId,
                User = approver,
                Description = "Quiero vender también",
                Status = SellerRequestStatus.Approved,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            });

        await database.SaveChangesAsync();
        return database;
    }

    private static SellerRequestsController CreateController(
        ApplicationDbContext database) =>
        new(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
}
