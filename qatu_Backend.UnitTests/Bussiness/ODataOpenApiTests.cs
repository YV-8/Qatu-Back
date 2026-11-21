using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OData.ModelBuilder;
using qatu_Backend.Api;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using Xunit;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ODataOpenApiTests
{
    [Fact]
    public async Task Document_ExposesODataParametersOnlyOnProductListEndpoints()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ProductsController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var products = new ODataConventionModelBuilder();
        products.ComplexType<CategoryDto>();
        products.EntitySet<ProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        var sellerProducts = new ODataConventionModelBuilder();
        sellerProducts.ComplexType<CategoryDto>();
        sellerProducts.EntitySet<SellerProductListItemDto>("Products")
            .EntityType.HasKey(product => product.ProductId);
        builder.Services.AddControllers().AddOData(options => options
            .Select().Filter().OrderBy().Count().SetMaxTop(ODataOpenApiTransformer.MaxTop)
            .AddRouteComponents("api/v1/seller", sellerProducts.GetEdmModel())
            .AddRouteComponents("api/v1", products.GetEdmModel()));
        Func<IServiceCollection, Action<OpenApiOptions>, IServiceCollection> addOpenApi =
            OpenApiServiceCollectionExtensions.AddOpenApi;
        addOpenApi(builder.Services, OpenApiConfiguration.Configure);
        builder.Services.AddSingleton<
            IAuthorizationPolicyProvider,
            AllowAllPolicyProvider>();
        builder.Services.AddSingleton<IProductService, TestProductService>();

        await using var app = builder.Build();
        app.MapOpenApi();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        using var document = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");

        var paths = document!.RootElement.GetProperty("paths");
        var publicPath = paths.GetProperty("/api/v1/Products");
        var sellerPath = paths.GetProperty("/api/v1/seller/products");
        AssertParameters(publicPath.GetProperty("get"));
        AssertParameters(sellerPath.GetProperty("get"));
        AssertNoODataParameters(paths.GetProperty("/api/v1/products/{productId}").GetProperty("get"));
        AssertNoODataParameters(sellerPath.GetProperty("post"));
        AssertNoODataParameters(paths.GetProperty("/api/v1/seller/products/{productId}").GetProperty("put"));
        AssertNoODataParameters(paths.GetProperty("/api/v1/seller/products/{productId}/status").GetProperty("patch"));
        Assert.False(publicPath.GetProperty("get").TryGetProperty("security", out _));
        Assert.True(sellerPath.GetProperty("get").GetProperty("security")[0].TryGetProperty("SupabaseJwt", out _));
        Assert.True(paths.GetProperty("/api/v1/me").GetProperty("get").GetProperty("security")[0].TryGetProperty("SupabaseJwt", out _));
        var payment = paths.GetProperty("/api/v1/orders/{orderId}/simulate-payment").GetProperty("post");
        Assert.True(payment.GetProperty("security")[0].TryGetProperty("SupabaseJwt", out _));
        Assert.Equal(new[] { "Buyer" },
            payment.GetProperty("x-required-roles").EnumerateArray().Select(role => role.GetString()));
        Assert.Contains("without charging money", payment.GetProperty("description").GetString());
        var createOrder = paths.GetProperty("/api/v1/orders").GetProperty("post");
        Assert.Contains("simulates payment without charging money", createOrder.GetProperty("description").GetString());
        Assert.Equal("bearer", document.RootElement.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("SupabaseJwt").GetProperty("scheme").GetString());

        var sellerGet = sellerPath.GetProperty("get");
        Assert.Equal(
            new[] { "Seller" },
            sellerGet.GetProperty("x-required-roles").EnumerateArray()
                .Select(role => role.GetString()));
        Assert.False(publicPath.GetProperty("get").TryGetProperty("x-required-roles", out _));
        Assert.True(sellerGet.GetProperty("responses").TryGetProperty("403", out var forbidden));
        Assert.Equal(
            $"#/components/schemas/{OpenApiConfiguration.AuthErrorSchemaName}",
            forbidden.GetProperty("content").GetProperty("application/json")
                .GetProperty("schema").GetProperty("$ref").GetString());
        Assert.Contains(
            "Role and permission matrix",
            document.RootElement.GetProperty("info").GetProperty("description").GetString());

        foreach (var route in new[] { "/api/v1/Products", "/api/v1/products", "/api/v1/seller/products" })
        {
            using var response = await client.GetAsync(
                route + "?%24filter=contains(Name%2C%27Cafe%27)&%24orderby=Price%20desc&%24select=ProductId%2CName&%24top=1&%24skip=0&%24count=true");
            response.EnsureSuccessStatusCode();
            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.Equal(2, body!.RootElement.GetProperty("@odata.count").GetInt32());
            Assert.Single(body.RootElement.GetProperty("value").EnumerateArray());
            Assert.Equal(2, body.RootElement.GetProperty("value")[0].GetProperty("ProductId").GetInt32());
            using var tooMany = await client.GetAsync(route + "?%24top=101");
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, tooMany.StatusCode);
        }

        using var countResponse = await client.GetAsync("/api/v1/Products/$count");
        countResponse.EnsureSuccessStatusCode();

        using var filtered = await client.GetFromJsonAsync<JsonDocument>(
            "/api/v1/seller/products?%24filter=Status%20eq%20%27draft%27");
        Assert.Equal(1, Assert.Single(filtered!.RootElement.GetProperty("value").EnumerateArray())
            .GetProperty("ProductId").GetInt32());
    }

    private static void AssertParameters(JsonElement operation)
    {
        var parameters = operation.GetProperty("parameters").EnumerateArray().ToArray();
        var expected = new Dictionary<string, string>
        {
            ["$filter"] = "string", ["$orderby"] = "string", ["$select"] = "string",
            ["$top"] = "integer", ["$skip"] = "integer", ["$count"] = "boolean"
        };
        Assert.Equal(expected.Count, parameters.Length);
        foreach (var (name, type) in expected)
        {
            var parameter = Assert.Single(parameters, item => item.GetProperty("name").GetString() == name);
            Assert.Equal("query", parameter.GetProperty("in").GetString());
            Assert.Equal(type, parameter.GetProperty("schema").GetProperty("type").GetString());
            Assert.True(parameter.TryGetProperty("example", out _));
        }
        var top = Assert.Single(parameters, item => item.GetProperty("name").GetString() == "$top");
        Assert.Equal(100, top.GetProperty("schema").GetProperty("maximum").GetInt32());
    }

    private static void AssertNoODataParameters(JsonElement operation)
    {
        if (operation.TryGetProperty("parameters", out var parameters))
        {
            Assert.DoesNotContain(parameters.EnumerateArray(),
                parameter => parameter.GetProperty("name").GetString()!.StartsWith('$'));
        }
    }

    private sealed class AllowAllPolicyProvider : IAuthorizationPolicyProvider
    {
        private static readonly AuthorizationPolicy Policy = new(
            new IAuthorizationRequirement[]
            {
                new AssertionRequirement(_ => true)
            },
            Array.Empty<string>());

        public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
            Task.FromResult(Policy);

        public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
            Task.FromResult<AuthorizationPolicy?>(null);

        public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
            Task.FromResult<AuthorizationPolicy?>(Policy);
    }

    private sealed class TestProductService : IProductService
    {
        public IQueryable<ProductListItemDto> GetPublishedProducts() =>
            new[]
            {
                new ProductListItemDto { ProductId = 1, Name = "Cafe A", Price = 10, Tags = [] },
                new ProductListItemDto { ProductId = 2, Name = "Cafe B", Price = 20, Tags = [] },
                new ProductListItemDto { ProductId = 3, Name = "Tea", Price = 30, Tags = [] }
            }.AsQueryable();

        public Task<IQueryable<SellerProductListItemDto>> GetSellerProductsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new[]
            {
                new SellerProductListItemDto { ProductId = 1, Name = "Cafe A", Price = 10, Status = "draft" },
                new SellerProductListItemDto { ProductId = 2, Name = "Cafe B", Price = 20, Status = "published" },
                new SellerProductListItemDto { ProductId = 3, Name = "Tea", Price = 30, Status = "published" }
            }.AsQueryable());

        public Task<ProductDetailsDto?> GetDetailsAsync(int productId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ProductStatusResponseDto> CreateAsync(PublishProductRequestDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ProductUpdateResponseDto> UpdateProductInfoAsync(int productId, UpdateProductInfoRequestDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ProductUpdateResponseDto> UpdateProductStatusAsync(int productId, UpdateProductStatusRequestDto request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
