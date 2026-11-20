using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;

namespace qatu_Backend.UnitTests.Security;

public sealed class SecurityHardeningTests
{
    private const string AllowedOrigin = "http://localhost:5173";

    [Fact]
    public async Task RateLimitedEndpoint_WhenLimitExceeded_Returns429EnvelopeAndRetryAfter()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var first = await client.GetAsync("/rate-limited");
        using var second = await client.GetAsync("/rate-limited");
        using var rejected = await client.GetAsync("/rate-limited");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var retryAfter));
        var retryAfterValue = Assert.Single(retryAfter!);
        Assert.True(int.TryParse(retryAfterValue, out var retryAfterSeconds));
        Assert.InRange(retryAfterSeconds, 1, 60);

        Assert.True(rejected.Headers.TryGetValues("X-Request-Id", out var requestIds));

        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        var error = body.RootElement.GetProperty("error");
        Assert.Equal("RATE_LIMITED", error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("requestId").GetString()));
        Assert.Equal(
            Assert.Single(requestIds!),
            error.GetProperty("requestId").GetString());
    }

    [Fact]
    public async Task SecurityHeaders_ArePresentOnApiResponse()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/api/probe");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", Single(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Single(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Single(response, "Referrer-Policy"));
        Assert.Contains("default-src 'none'", Single(response, "Content-Security-Policy"));
        Assert.Equal("same-site", Single(response, "Cross-Origin-Resource-Policy"));
    }

    [Fact]
    public async Task SecurityHeaders_AreSkippedForSwaggerAssets()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Cors_WithConfiguredOrigin_AllowsThatOrigin()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/probe");
        request.Headers.Add("Origin", AllowedOrigin);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AllowedOrigin, Single(response, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_WithForeignOrigin_DoesNotAllowThatOrigin()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/probe");
        request.Headers.Add("Origin", "http://evil.example.com");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_ExposesRetryAfterHeader()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/probe");
        request.Headers.Add("Origin", AllowedOrigin);

        using var response = await client.SendAsync(request);

        var exposed = Single(response, "Access-Control-Expose-Headers");
        Assert.Contains("Retry-After", exposed, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cors_PreflightWithForeignOrigin_ReturnsNoAllowedOrigin()
    {
        await using var app = await StartAppAsync();
        using var client = app.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/probe");
        request.Headers.Add("Origin", "http://evil.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void SensitiveControllers_DeclareRateLimitingPolicies()
    {
        var sellerRequestIds = typeof(SellerRequestsController)
            .GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: false)
            .Cast<EnableRateLimitingAttribute>()
            .Select(attribute => attribute.PolicyName)
            .ToList();

        Assert.Contains(RateLimitPolicyNames.SellerRequests, sellerRequestIds);

        var login = typeof(AuthController)
            .GetMethod(nameof(AuthController.Login))!;
        var loginPolicies = login
            .GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: false)
            .Cast<EnableRateLimitingAttribute>()
            .Select(attribute => attribute.PolicyName)
            .ToList();

        Assert.Contains(RateLimitPolicyNames.AuthLogin, loginPolicies);
    }

    private static string Single(HttpResponseMessage response, string header)
    {
        Assert.True(
            response.Headers.TryGetValues(header, out var values),
            $"Expected header '{header}' on the response.");
        return Assert.Single(values!);
    }

    private static async Task<TestApp> StartAppAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(SecurityHardeningTests).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = AllowedOrigin,
                ["RateLimiting:SellerRequests:PermitLimit"] = "2",
                ["RateLimiting:SellerRequests:WindowSeconds"] = "60"
            });

        builder.Services.AddQatuCors(builder.Configuration);
        builder.Services.AddQatuRateLimiting(builder.Configuration);

        var app = builder.Build();

        app.UseQatuSecurityHeaders();
        app.UseCors(CorsSetup.FrontendPolicy);
        app.UseRateLimiter();

        app.MapGet("/api/probe", () => Results.Ok(new { ok = true }));
        app.MapGet("/swagger/index.html", () => Results.Content("<html></html>", "text/html"));
        app.MapGet("/rate-limited", () => Results.Ok(new { ok = true }))
            .RequireRateLimiting(RateLimitPolicyNames.SellerRequests);

        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();

        return new TestApp(app, new Uri(address));
    }

    private sealed class TestApp(WebApplication app, Uri address) : IAsyncDisposable
    {
        private readonly HttpClient _client = new() { BaseAddress = address };

        public HttpClient CreateClient()
        {
            _client.DefaultRequestHeaders.Clear();
            _client.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
            return _client;
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await app.DisposeAsync();
        }
    }
}
