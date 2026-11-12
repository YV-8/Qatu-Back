using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;

namespace qatu_Backend.UnitTests.Security;

public sealed class JwtValidationTests
{
    private const string ValidIssuer = "https://kwjmqbbrlblssgmjchfd.supabase.co/auth/v1";
    private const string ValidAudience = "authenticated";
    private const string SigningSecret = "unit-test-jwt-secret-key-at-least-32-bytes!";
    private const string OtherSecret = "different-jwt-secret-key-at-least-32-bytes!";

    [Fact]
    public async Task MeEndpoint_WithoutAuthorizationHeader_Returns401TokenMissing()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_MISSING", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithExpiredToken_Returns401TokenExpired()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        var token = CreateJwt(
            issuer: ValidIssuer,
            audience: ValidAudience,
            secret: SigningSecret,
            notBefore: DateTime.UtcNow.AddMinutes(-20),
            expires: DateTime.UtcNow.AddMinutes(-10));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_EXPIRED", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithManipulatedSignature_Returns401TokenInvalidSignature()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        var token = CreateJwt(
            issuer: ValidIssuer,
            audience: ValidAudience,
            secret: OtherSecret,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(30));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_INVALID_SIGNATURE", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithInvalidIssuer_Returns401TokenInvalidIssuer()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        var token = CreateJwt(
            issuer: "https://untrusted-project.supabase.co/auth/v1",
            audience: ValidAudience,
            secret: SigningSecret,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(30));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_INVALID_ISSUER", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithInvalidAudience_Returns401TokenInvalidAudience()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        var token = CreateJwt(
            issuer: ValidIssuer,
            audience: "wrong-audience",
            secret: SigningSecret,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(30));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_INVALID_AUDIENCE", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithMalformedToken_Returns401TokenInvalid()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "not-a-valid-jwt");

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal("TOKEN_INVALID", error.Code);
    }

    [Fact]
    public async Task MeEndpoint_WithValidToken_InjectsIdentityAndCreatesBuyerUser()
    {
        await using var app = await StartTestServerAsync();
        using var client = app.CreateClient();
        var token = CreateJwt(
            issuer: ValidIssuer,
            audience: ValidAudience,
            secret: SigningSecret,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(30),
            sub: "supabase-user-123",
            email: "monica@qatu.bo");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("monica", doc.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("buyer", doc.RootElement.GetProperty("role").GetString());
    }

    private static string CreateJwt(
        string issuer,
        string audience,
        string secret,
        DateTime notBefore,
        DateTime expires,
        string sub = "test-subject-id",
        string email = "tester@qatu.bo")
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = notBefore,
            Expires = expires,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", sub),
                new Claim("email", email)
            ]),
            SigningCredentials = credentials
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(descriptor);
        return handler.WriteToken(token);
    }

    private static async Task<ApiErrorDto> ReadErrorAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new ApiErrorDto(
            doc.RootElement.GetProperty("code").GetString()!,
            doc.RootElement.GetProperty("message").GetString());
    }

    private static async Task<TestApp> StartTestServerAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(CurrentUserController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var dbName = $"jwt_test_{Guid.NewGuid():N}";
        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(dbName));

        builder.Services.AddControllers();

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningSecret));

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = ValidIssuer,
                    ValidateAudience = true,
                    ValidAudience = ValidAudience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = ["ES256", "RS256", "HS256"],
                    IssuerSigningKeyResolver = (_, _, _, _) => [signingKey]
                };
                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = ctx =>
                    {
                        ctx.HttpContext.Items["auth_error"] = ctx.Exception switch
                        {
                            SecurityTokenExpiredException => "TOKEN_EXPIRED",
                            SecurityTokenInvalidSignatureException
                                or SecurityTokenSignatureKeyNotFoundException => "TOKEN_INVALID_SIGNATURE",
                            SecurityTokenInvalidIssuerException => "TOKEN_INVALID_ISSUER",
                            SecurityTokenInvalidAudienceException => "TOKEN_INVALID_AUDIENCE",
                            _ => "TOKEN_INVALID"
                        };
                        return Task.CompletedTask;
                    },
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse();
                        var code = ctx.HttpContext.Items["auth_error"] as string ?? "TOKEN_MISSING";
                        var message = code switch
                        {
                            "TOKEN_MISSING" => "Authentication token is required.",
                            "TOKEN_EXPIRED" => "Authentication token has expired.",
                            "TOKEN_INVALID_SIGNATURE" => "Authentication token signature is invalid.",
                            "TOKEN_INVALID_ISSUER" => "Authentication token issuer is not trusted.",
                            "TOKEN_INVALID_AUDIENCE" => "Authentication token audience is not valid.",
                            _ => "Authentication token is invalid."
                        };
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await ctx.Response.WriteAsJsonAsync(new ApiErrorDto(code, message));
                    }
                };
            });

        builder.Services.AddScoped<IClaimsTransformation, DbRoleClaimsTransformation>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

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
}

