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
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OData.ModelBuilder;
using Microsoft.OData.UriParser;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.UnitTests.Security;

public sealed class AdminOrderHistoryTests
{
    [Fact]
    public async Task History_ReturnsAllBuyersAndStatuses_AndAppliesOData()
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        var buyer = database.Users.Single(user => user.ExternalIdentityId == CallerTestData.BuyerSubject);
        var otherBuyer = database.Users.Single(user => user.ExternalIdentityId == CallerTestData.AdminSubject);
        database.Orders.AddRange(
            Order(1, buyer.UserId, OrderStatus.Paid, 20),
            Order(2, otherBuyer.UserId, OrderStatus.Cancelled, 30),
            Order(3, buyer.UserId, OrderStatus.Pending, 5));
        await database.SaveChangesAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Sub", CallerTestData.AdminSubject);

        using var allResponse = await client.GetAsync("/api/v1/admin/metrics/orders");
        Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
        using var all = JsonDocument.Parse(await allResponse.Content.ReadAsStringAsync());
        var orders = all.RootElement.ValueKind == JsonValueKind.Array
            ? all.RootElement
            : all.RootElement.GetProperty("value");
        Assert.Equal(3, orders.GetArrayLength());
        Assert.Contains(orders.EnumerateArray(), order => order.GetProperty("buyerId").GetGuid() == otherBuyer.UserId);
        Assert.Contains(orders.EnumerateArray(), order => order.GetProperty("status").GetString() == "Cancelled");
        Assert.Equal("Snapshot", orders[0].GetProperty("items")[0].GetProperty("productName").GetString());

        using var response = await client.GetAsync(
            "/api/v1/admin/metrics/orders?$filter=TotalAmount%20gt%2010&$orderby=OrderId%20desc&$top=1&$skip=1&$count=true");
        var responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, responseBody);
        using var body = JsonDocument.Parse(responseBody);
        Assert.Equal(2, body.RootElement.GetProperty("@odata.count").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("value")[0].GetProperty("orderId").GetInt32());

        using var selectResponse = await client.GetAsync(
            "/api/v1/admin/metrics/orders?$select=OrderId,TotalAmount&$orderby=OrderId&$top=1");
        var selectBody = await selectResponse.Content.ReadAsStringAsync();
        Assert.True(selectResponse.StatusCode == HttpStatusCode.OK, selectBody);
        using var selected = JsonDocument.Parse(selectBody);
        var selectedOrder = selected.RootElement.GetProperty("value")[0];
        Assert.Equal(1, selectedOrder.GetProperty("OrderId").GetInt32());
        Assert.False(selectedOrder.TryGetProperty("BuyerId", out _));

        using var dateResponse = await client.GetAsync(
            "/api/v1/admin/metrics/orders?$filter=CreatedAt%20ge%202026-01-02T00:00:00Z&$orderby=CreatedAt");
        var dateBody = await dateResponse.Content.ReadAsStringAsync();
        Assert.True(dateResponse.StatusCode == HttpStatusCode.OK, dateBody);
        using var dated = JsonDocument.Parse(dateBody);
        Assert.Equal(2, dated.RootElement.GetProperty("value").GetArrayLength());

        using var invalidResponse = await client.GetAsync("/api/v1/admin/metrics/orders?$top=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
    }

    [Theory]
    [InlineData("?$filter=CreatedAt%20ge%202026-01-01T00:00:00Z")]
    [InlineData("?$orderby=UpdatedAt%20desc")]
    [InlineData("?$filter=TotalAmount%20gt%2010&$orderby=OrderId%20desc&$top=1")]
    [InlineData("?$filter=Status%20eq%20qatu_Backend.Domain.Enums.OrderStatus'Paid'")]
    public void History_ODataQuery_TranslatesToPostgres(string queryString)
    {
        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var database = new ApplicationDbContext(dbOptions);
        var modelBuilder = new ODataConventionModelBuilder();
        modelBuilder.EntitySet<OrderHistoryResponse>("Orders").EntityType.HasKey(order => order.OrderId);
        var queryContext = new ODataQueryContext(modelBuilder.GetEdmModel(), typeof(OrderHistoryResponse), new ODataPath());
        var request = new DefaultHttpContext().Request;
        request.QueryString = new QueryString(queryString);
        var options = new ODataQueryOptions<OrderHistoryResponse>(queryContext, request);
        var query = new AdminOrderHistoryService(new OrderHistoryRepository(database)).GetHistory();

        var filtered = (IQueryable)options.ApplyTo(query);
        Assert.Contains("SELECT", filtered.ToQueryString());
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(CallerTestData.BuyerSubject, HttpStatusCode.Forbidden)]
    [InlineData(CallerTestData.ApprovedSellerSubject, HttpStatusCode.Forbidden)]
    public async Task History_RequiresAdministrator(string? subject, HttpStatusCode expected)
    {
        await using var database = await CallerTestData.CreateDatabaseAsync();
        await using var app = await StartAppAsync(database);
        using var client = app.CreateClient();
        if (subject is not null)
            client.DefaultRequestHeaders.Add("X-Test-Sub", subject);

        using var response = await client.GetAsync("/api/v1/admin/metrics/orders");
        Assert.Equal(expected, response.StatusCode);
    }

    private static Order Order(int id, Guid buyerId, OrderStatus status, decimal total) => new()
    {
        OrderId = id,
        BuyerId = buyerId,
        Status = status,
        TotalAmount = total,
        CreatedAt = new DateTime(2026, 1, id, 0, 0, 0, DateTimeKind.Utc),
        UpdatedAt = new DateTime(2026, 1, id, 0, 0, 0, DateTimeKind.Utc),
        Items = [new OrderItem { ProductId = id, ProductName = "Snapshot", Quantity = 1, UnitPrice = total }]
    };

    private static async Task<TestApp> StartAppAsync(ApplicationDbContext database)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AdminOrderHistoryController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(database);
        builder.Services.AddScoped<IOrderHistoryRepository, OrderHistoryRepository>();
        builder.Services.AddScoped<IAdminOrderHistoryService, AdminOrderHistoryService>();
        var publicModel = new ODataConventionModelBuilder();
        publicModel.ComplexType<CategoryDto>();
        publicModel.EntitySet<ProductListItemDto>("Products").EntityType.HasKey(product => product.ProductId);
        var sellerModel = new ODataConventionModelBuilder();
        sellerModel.ComplexType<CategoryDto>();
        sellerModel.EntitySet<SellerProductListItemDto>("Products").EntityType.HasKey(product => product.ProductId);
        builder.Services.AddControllers().AddOData(options =>
            options.Select().Filter().OrderBy().Count().SetMaxTop(100)
                .AddRouteComponents("api/v1", publicModel.GetEdmModel())
                .AddRouteComponents("api/v1/seller", sellerModel.GetEdmModel()));
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, RolePolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, RoleAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, WebApiAuthorizationResultHandler>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IUserRepository>(new UserRepository(database));
        builder.Services.AddScoped<ICallerResolver, CallerResolver>();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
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
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var subject = Request.Headers["X-Test-Sub"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(subject))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim("sub", subject)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
