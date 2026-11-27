using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.OData;
using Microsoft.OData.ModelBuilder;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Bussiness.Dtos;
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
    public async Task OrderHistory_WithBuyerToken_ReturnsOnlyOwnOrders()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var buyerId = database.Users.Single(user => user.ExternalIdentityId == CallerTestData.BuyerSubject).UserId;
        var now = DateTime.UtcNow;
        database.Orders.AddRange(
            new qatu_Backend.Domain.Entities.Order { OrderId = 1, BuyerId = buyerId, CreatedAt = now.AddDays(-1) },
            new qatu_Backend.Domain.Entities.Order { OrderId = 2, BuyerId = buyerId, CreatedAt = now },
            new qatu_Backend.Domain.Entities.Order { OrderId = 3, BuyerId = Guid.NewGuid(), CreatedAt = now.AddDays(1) });
        await database.SaveChangesAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.BuyerSubject);

        using var response = await client.GetAsync("/api/v1/orders?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var history = await response.Content.ReadFromJsonAsync<BuyerOrderHistoryResponseDto>();
        Assert.NotNull(history);
        Assert.Equal(2, history!.TotalCount);
        Assert.Equal(2, Assert.Single(history.Items).OrderId);
        Assert.Equal(1, history.PageSize);
    }

    [Theory]
    [InlineData("/api/v1/orders?page=0")]
    [InlineData("/api/v1/orders?pageSize=101")]
    [InlineData("/api/v1/orders?pageSize=0")]
    public async Task OrderHistory_WithInvalidPagination_Returns400(string url)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.BuyerSubject);

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OrderHistory_WithoutToken_Returns401()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/api/v1/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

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

    [Theory]
    [InlineData("GET", "/api/v1/products")]
    [InlineData("GET", "/api/v1/categories")]
    public async Task PublicCatalog_WithoutToken_Returns200(string method, string path)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/v1/categories", null, 401)]
    [InlineData("POST", "/api/v1/categories", CallerTestData.BuyerSubject, 403)]
    [InlineData("POST", "/api/v1/categories", CallerTestData.ApprovedSellerSubject, 403)]
    [InlineData("POST", "/api/v1/seller/products", null, 401)]
    [InlineData("POST", "/api/v1/seller/products", CallerTestData.BuyerSubject, 403)]
    [InlineData("POST", "/api/v1/seller/products", CallerTestData.AdminSubject, 403)]
    [InlineData("POST", "/api/v1/seller/products", CallerTestData.PendingSellerSubject, 403)]
    [InlineData("PUT", "/api/v1/seller/products/1", CallerTestData.BuyerSubject, 403)]
    [InlineData("PATCH", "/api/v1/seller/products/1/status", CallerTestData.BuyerSubject, 403)]
    [InlineData("POST", "/api/v1/orders", null, 401)]
    [InlineData("GET", "/api/v1/users", CallerTestData.BuyerSubject, 403)]
    [InlineData("GET", "/api/v1/users", CallerTestData.ApprovedSellerSubject, 403)]
    [InlineData("GET", "/api/v1/dashboard/stats", CallerTestData.BuyerSubject, 403)]
    [InlineData("GET", "/api/v1/seller-requests", CallerTestData.ApprovedSellerSubject, 403)]
    [InlineData("GET", "/api/v1/admin/metrics/users", null, 401)]
    [InlineData("GET", "/api/v1/admin/metrics/users", CallerTestData.BuyerSubject, 403)]
    [InlineData("GET", "/api/v1/admin/metrics/users", CallerTestData.ApprovedSellerSubject, 403)]
    [InlineData("POST", "/api/v1/ratings", null, 401)]
    [InlineData("POST", "/api/v1/seller-reviews", null, 401)]
    public async Task RealEndpoint_WithoutRequiredRole_RejectsBeforeAction(
        string method, string path, string? subject, int expectedStatus)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        if (subject is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Sub", subject);
        }
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = JsonContent.Create(new { name = "Blocked category" })
        };

        using var response = await client.SendAsync(request);

        Assert.Equal((HttpStatusCode)expectedStatus, response.StatusCode);
        if (expectedStatus == 403)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var error = body.RootElement.GetProperty("error");
            Assert.Equal("FORBIDDEN_ROLE", error.GetProperty("code").GetString());
            Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
        }
        Assert.Empty(database.Categories);
        Assert.Empty(database.Products);
    }

    [Theory]
    [InlineData("/api/v1/users", CallerTestData.AdminSubject)]
    [InlineData("/api/v1/dashboard/stats", CallerTestData.AdminSubject)]
    [InlineData("/api/v1/seller-requests", CallerTestData.AdminSubject)]
    [InlineData("/api/v1/admin/metrics/users", CallerTestData.AdminSubject)]
    [InlineData("/api/v1/seller/products", CallerTestData.ApprovedSellerSubject)]
    public async Task RealEndpoint_WithRequiredRole_Returns200(string path, string subject)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", subject);

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PublicProductDetails_WithoutToken_ReachesNotFoundInsteadOfUnauthorized()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/api/v1/products/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithApprovedSeller_PersistsInOwnWorkspace()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.ApprovedSellerSubject);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/seller/products", new { name = "Handmade bag", stockQuantity = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(CallerTestData.ApprovedSellerId, Assert.Single(database.Products).SellerId);
    }

    [Fact]
    public async Task CreateProduct_WithLegacyNonUsdCurrency_Returns422()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.ApprovedSellerSubject);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/seller/products",
            new { name = "Handmade bag", price = 20, stockQuantity = 1, currency = "EUR" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(database.Products);
    }

    [Fact]
    public async Task CreateCategory_WithAdmin_PersistsAndIsPubliclyVisible()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.AdminSubject);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/categories", new { name = "  Crafts  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);
        Assert.True(created.CategoryId > 0);
        Assert.Equal("Crafts", created.Name);
        Assert.Equal("Crafts", Assert.Single(database.Categories).Name);

        client.DefaultRequestHeaders.Remove("X-Test-Sub");
        var categories = await client.GetFromJsonAsync<List<CategoryDto>>("/api/v1/categories");
        Assert.Equal(created.CategoryId, Assert.Single(categories!).CategoryId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("long")]
    public async Task CreateCategory_WithInvalidName_Returns400(string? name)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.AdminSubject);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/categories", new { name = name == "long" ? new string('x', 101) : name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(database.Categories);
    }

    [Fact]
    public async Task CreateCategory_WithDuplicateName_Returns409()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.AdminSubject);
        using var first = await client.PostAsJsonAsync("/api/v1/categories", new { name = "Crafts" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var duplicate = await client.PostAsJsonAsync("/api/v1/categories", new { name = " cRAFTS " });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var body = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.Equal("CATEGORY_ALREADY_EXISTS", body.RootElement.GetProperty("code").GetString());
        Assert.Single(database.Categories);
    }

    private static async Task<TestApp> StartAppAsync(ApplicationDbContext database)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(SellerProductsController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Services.AddSingleton(database);
        var publicModel = new ODataConventionModelBuilder();
        publicModel.ComplexType<CategoryDto>();
        publicModel.EntitySet<ProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        var sellerModel = new ODataConventionModelBuilder();
        sellerModel.ComplexType<CategoryDto>();
        sellerModel.EntitySet<SellerProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        builder.Services.AddControllers()
            .AddOData(options =>
            options.Select().Filter().OrderBy().Count().SetMaxTop(100)
                .AddRouteComponents("api/v1", publicModel.GetEdmModel())
                .AddRouteComponents("api/v1/seller", sellerModel.GetEdmModel()));
        builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
        builder.Services.AddScoped<ICategoryService, CategoryService>();
        builder.Services.AddScoped<IProductRepository, ProductRepository>();
        builder.Services.AddScoped<IProductService, ProductService>();
        builder.Services.AddScoped<IOrderService, OrderService>();
        builder.Services.AddScoped<ICurrentSellerProvider, ClaimsSellerProvider>();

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
        app.MapControllers();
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
