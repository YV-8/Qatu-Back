using qatu_Backend.Api.Security;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Security;

public sealed class CallerResolverTests
{
    [Fact]
    public async Task ResolveAsync_WhenSellerIsApproved_ReturnsBuyerAndSellerRoles()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.ApprovedSellerSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Denial);
        Assert.NotNull(resolution.Caller);
        Assert.Contains(AppRole.Buyer, resolution.Caller.Roles);
        Assert.Contains(AppRole.Seller, resolution.Caller.Roles);
        Assert.Equal(CallerTestData.ApprovedSellerId, resolution.Caller.SellerId);
        Assert.Equal(SellerStatus.Approved, resolution.Caller.SellerStatus);
    }

    [Fact]
    public async Task ResolveAsync_WhenUserIsNotSeller_ReturnsBuyerOnly()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.BuyerSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Denial);
        Assert.NotNull(resolution.Caller);
        var role = Assert.Single(resolution.Caller.Roles);
        Assert.Equal(AppRole.Buyer, role);
        Assert.Null(resolution.Caller.SellerId);
    }

    [Fact]
    public async Task ResolveAsync_WhenSellerIsPending_DoesNotGrantSellerRole()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.PendingSellerSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Denial);
        Assert.NotNull(resolution.Caller);
        Assert.DoesNotContain(AppRole.Seller, resolution.Caller.Roles);
        Assert.Null(resolution.Caller.SellerId);
    }

    [Fact]
    public async Task ResolveAsync_WhenUserIsInactive_ReturnsAccountSuspended()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.InactiveUserSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Caller);
        Assert.NotNull(resolution.Denial);
        Assert.Equal(403, resolution.Denial.StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED", resolution.Denial.Code);
    }

    [Fact]
    public async Task ResolveAsync_WhenSellerProfileIsSuspended_ReturnsAccountSuspended()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.SuspendedSellerSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Caller);
        Assert.NotNull(resolution.Denial);
        Assert.Equal(403, resolution.Denial.StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED", resolution.Denial.Code);
    }

    [Fact]
    public async Task ResolveAsync_WhenSubjectIsMissing_ReturnsUnauthorized()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(subject: null));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Caller);
        Assert.NotNull(resolution.Denial);
        Assert.Equal(401, resolution.Denial.StatusCode);
        Assert.Equal("AUTH_SUBJECT_MISSING", resolution.Denial.Code);
    }

    [Fact]
    public async Task ResolveAsync_WhenUserIsNotRegistered_ReturnsForbiddenRole()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext("supabase-user-without-database-row"));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Caller);
        Assert.NotNull(resolution.Denial);
        Assert.Equal(403, resolution.Denial.StatusCode);
        Assert.Equal("FORBIDDEN_ROLE", resolution.Denial.Code);
    }

    [Fact]
    public async Task ResolveAsync_WhenUserIsAdmin_GrantsAdminRole()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var resolver = CallerTestData.CreateResolver(
            database,
            CallerTestData.CreateHttpContext(CallerTestData.AdminSubject));

        var resolution = await resolver.ResolveAsync();

        Assert.Null(resolution.Denial);
        Assert.NotNull(resolution.Caller);
        Assert.Contains(AppRole.Admin, resolution.Caller.Roles);
        Assert.Contains(AppRole.Buyer, resolution.Caller.Roles);
    }

    [Fact]
    public async Task ResolveAsync_IsCachedForTheCurrentRequest()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var httpContext = CallerTestData.CreateHttpContext(CallerTestData.BuyerSubject);
        var resolver = CallerTestData.CreateResolver(database, httpContext);

        var first = await resolver.ResolveAsync();
        var second = await resolver.ResolveAsync();

        Assert.Same(first, second);
        Assert.True(httpContext.Items.ContainsKey(CallerResolver.HttpContextItemKey));
    }
}
