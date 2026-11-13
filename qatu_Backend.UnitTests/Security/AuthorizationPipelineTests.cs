using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.UnitTests.Security;

public sealed class AuthorizationPipelineTests
{
    [Fact]
    public async Task SecureEndpoint_WithoutToken_Returns401()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/secure");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SecureEndpoint_WithBuyerToken_Returns403ForbiddenRoleEnvelope()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.BuyerSubject);

        using var response = await client.GetAsync("/secure");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Request-Id", out var requestIds));

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = body.RootElement.GetProperty("error");
        Assert.Equal("FORBIDDEN_ROLE", error.GetProperty("code").GetString());
        Assert.Equal(requestIds!.Single(), error.GetProperty("requestId").GetString());
    }

    [Fact]
    public async Task SecureEndpoint_WithSuspendedToken_Returns403AccountSuspended()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.InactiveUserSubject);

        using var response = await client.GetAsync("/secure");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            "ACCOUNT_SUSPENDED",
            body.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task SecureEndpoint_WithApprovedSellerToken_Returns200()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.ApprovedSellerSubject);

        using var response = await client.GetAsync("/secure");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_WithBuyerToken_Returns403ForbiddenRole()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.BuyerSubject);

        using var response = await client.GetAsync("/admin-secure");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            "FORBIDDEN_ROLE",
            body.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task AdminEndpoint_WithAdminToken_Returns200()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.AdminSubject);

        using var response = await client.GetAsync("/admin-secure");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<TestApp> StartAppAsync(ApplicationDbContext database)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(SellerProductsController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(
                "Test",
                _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, RolePolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, RoleAuthorizationHandler>();
        builder.Services.AddSingleton<
            IAuthorizationMiddlewareResultHandler,
            WebApiAuthorizationResultHandler>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IUserRepository>(new UserRepository(database));
        builder.Services.AddScoped<ICallerResolver, CallerResolver>();

        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/secure", () => Results.Ok(new { ok = true }))
            .RequireAuthorization(
                AuthorizeRolesAttribute.BuildPolicy([AppRole.Seller]));
        app.MapGet("/admin-secure", () => Results.Ok(new { ok = true }))
            .RequireAuthorization(
                AuthorizeRolesAttribute.BuildPolicy([AppRole.Admin]));

        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();

        return new TestApp(app, new Uri(address));
    }

    private sealed class TestApp(WebApplication app, Uri address) : IAsyncDisposable
    {
        public HttpClient CreateClient() => new() { BaseAddress = address };

        public async ValueTask DisposeAsync()
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private sealed class HeaderAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var subject = Request.Headers["X-Test-Sub"].FirstOrDefault();

            if (string.IsNullOrWhiteSpace(subject))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim("sub", subject)],
                authenticationType: Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
