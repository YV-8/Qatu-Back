using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using qatu_Backend.Api.Security;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Security;

public sealed class RoleAuthorizationHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenCallerHasSellerRole_Succeeds()
    {
        var context = await AuthorizeAsync(
            CallerTestData.ApprovedSellerSubject,
            AppRole.Seller);

        Assert.True(context.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_WhenBuyerRequestsSellerRole_FailsWithForbiddenRole()
    {
        var context = await AuthorizeAsync(
            CallerTestData.BuyerSubject,
            AppRole.Seller);

        Assert.False(context.HasSucceeded);
        Assert.Contains(
            context.FailureReasons,
            reason => reason.Message == "FORBIDDEN_ROLE");
    }

    [Fact]
    public async Task HandleAsync_WhenAccountIsSuspended_FailsWithAccountSuspended()
    {
        var context = await AuthorizeAsync(
            CallerTestData.InactiveUserSubject,
            AppRole.Seller);

        Assert.False(context.HasSucceeded);
        Assert.Contains(
            context.FailureReasons,
            reason => reason.Message == "ACCOUNT_SUSPENDED");
    }

    [Fact]
    public async Task HandleAsync_WhenSellerProfileIsSuspended_FailsWithAccountSuspended()
    {
        var context = await AuthorizeAsync(
            CallerTestData.SuspendedSellerSubject,
            AppRole.Seller);

        Assert.False(context.HasSucceeded);
        Assert.Contains(
            context.FailureReasons,
            reason => reason.Message == "ACCOUNT_SUSPENDED");
    }

    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_DoesNotSucceed()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var httpContext = CallerTestData.CreateHttpContext(subject: null);
        var handler = new RoleAuthorizationHandler(
            CallerTestData.CreateResolver(database, httpContext),
            new HttpContextAccessor { HttpContext = httpContext });
        var requirement = new RoleRequirement([AppRole.Seller]);
        var context = new AuthorizationHandlerContext(
            [requirement],
            httpContext.User,
            resource: null);

        await handler.HandleAsync(context);

        Assert.False(context.HasSucceeded);
        Assert.Empty(context.FailureReasons);
    }

    private static async Task<AuthorizationHandlerContext> AuthorizeAsync(
        string subject,
        AppRole requiredRole)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var httpContext = CallerTestData.CreateHttpContext(subject);
        var handler = new RoleAuthorizationHandler(
            CallerTestData.CreateResolver(database, httpContext),
            new HttpContextAccessor { HttpContext = httpContext });
        var requirement = new RoleRequirement([requiredRole]);
        var context = new AuthorizationHandlerContext(
            [requirement],
            httpContext.User,
            resource: null);

        await handler.HandleAsync(context);
        return context;
    }
}
