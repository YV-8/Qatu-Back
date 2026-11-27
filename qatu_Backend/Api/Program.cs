using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.Diagnostics;
using System.Text.Json.Serialization;
using qatu_Backend.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OData.ModelBuilder;
using qatu_Backend.Api;
using qatu_Backend.Api.Hubs;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.DataAccess.Seeding;
using qatu_Backend.Domain.Interfaces;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

var odataModelBuilder = new ODataConventionModelBuilder();
odataModelBuilder.ComplexType<CategoryDto>();
var productsEntitySet = odataModelBuilder.EntitySet<ProductListItemDto>("Products");
productsEntitySet.EntityType.HasKey(product => product.ProductId);
var odataModel = odataModelBuilder.GetEdmModel();
var sellerODataModelBuilder = new ODataConventionModelBuilder();
sellerODataModelBuilder.ComplexType<CategoryDto>();
sellerODataModelBuilder.EntitySet<SellerProductListItemDto>("Products")
    .EntityType.HasKey(product => product.ProductId);
var sellerODataModel = sellerODataModelBuilder.GetEdmModel();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICallerResolver, CallerResolver>();
builder.Services.AddScoped<ICurrentSellerProvider, ClaimsSellerProvider>();
builder.Services.AddControllers().AddOData(options =>
{
    options
        .Select()
        .Filter()
        .OrderBy()
        .Count()
        .SetMaxTop(ODataOpenApiTransformer.MaxTop)
        .AddRouteComponents("api/v1/seller", sellerODataModel)
        .AddRouteComponents("api/v1", odataModel);
});

builder.Services.AddOpenApi(OpenApiConfiguration.Configure);

var authConfiguration = builder.Configuration.GetSection("Auth");
var supabaseUrl = authConfiguration["SupabaseUrl"];
var configuredIssuer = authConfiguration["Issuer"];
var jwtSecret = authConfiguration["JwtSecret"];

var issuer = !string.IsNullOrWhiteSpace(supabaseUrl)
    ? $"{supabaseUrl.TrimEnd('/')}/auth/v1"
    : configuredIssuer?.TrimEnd('/');

if (string.IsNullOrWhiteSpace(issuer))
{
    throw new InvalidOperationException(
        "Auth:SupabaseUrl or Auth:Issuer must be configured to validate Supabase access tokens.");
}

var jwks = new SupabaseJwksProvider($"{issuer}/.well-known/jwks.json");
var fallbackSymmetricKey = !string.IsNullOrWhiteSpace(jwtSecret)
    ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
    : null;

builder.Services.AddHttpClient<ISupabaseAuthClient, SupabaseAuthClient>((services, client) =>
{
    var publishableKey = authConfiguration["SupabasePublishableKey"];

    if (string.IsNullOrWhiteSpace(supabaseUrl) || string.IsNullOrWhiteSpace(publishableKey))
    {
        throw new InvalidOperationException(
            "Auth:SupabaseUrl and Auth:SupabasePublishableKey must be configured to enable login.");
    }

    client.BaseAddress = new Uri($"{supabaseUrl.TrimEnd('/')}/auth/v1/");
    client.DefaultRequestHeaders.Add("apikey", publishableKey);
    client.Timeout = TimeSpan.FromSeconds(10);
});

/**Add authentication  use tokenvalidation parameters to validate the token  */
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = authConfiguration["Audience"] ?? "authenticated",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = ["ES256", "RS256", "HS256"],
            IssuerSigningKeyResolver = (_, _, kid, _) =>
            {
                var jwksKeys = jwks.GetKeys(kid).ToList();
                if (jwksKeys.Count > 0)
                {
                    return jwksKeys;
                }

                return fallbackSymmetricKey is not null ? [fallbackSymmetricKey] : [];
            }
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
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new ApiErrorDto(
                    "FORBIDDEN",
                    "You do not have permission to perform this action."));
            }
        };
    });

builder.Services.AddScoped<IClaimsTransformation, DbRoleClaimsTransformation>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, RolePolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, RoleAuthorizationHandler>();
builder.Services.AddSingleton<
    IAuthorizationMiddlewareResultHandler,
    WebApiAuthorizationResultHandler>();

builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IPublicSellerRepository, PublicSellerRepository>();
builder.Services.AddScoped<IPublicSellerService, PublicSellerService>();
builder.Services.AddScoped<ISellerDashboardService, SellerDashboardService>();
builder.Services.AddScoped<ISellerRequestService, SellerRequestService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductCommentService, ProductCommentService>();
builder.Services.AddScoped<IProductStockNotifier, SignalRProductStockNotifier>();
builder.Services.AddSignalR();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderHistoryRepository, OrderHistoryRepository>();
builder.Services.AddScoped<IAdminOrderHistoryService, AdminOrderHistoryService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiErrorDto(
                "RATE_LIMIT_EXCEEDED",
                "Too many comment requests. Please wait a minute before trying again."),
            cancellationToken);
    };
    options.AddPolicy("ProductCommentsPolicy", httpContext =>
    {
        var userKey = httpContext.User.FindFirst("sub")?.Value
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";
        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            userKey,
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddQatuCors(builder.Configuration);
builder.Services.AddQatuRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseQatuSecurityHeaders();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;

        if (exception is not null)
        {
            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GlobalExceptionHandler");

            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await context.Response.WriteAsJsonAsync(new ApiErrorDto(
            "INTERNAL_SERVER_ERROR",
            "Something went wrong. Please try again later."));
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Qatu API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Qatu API - Swagger";
    });

    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await dbContext.Database.MigrateAsync();
    await dbContext.Database.ExecuteSqlRawAsync("""
    CREATE EXTENSION IF NOT EXISTS unaccent WITH SCHEMA extensions;
    CREATE OR REPLACE FUNCTION public.f_unaccent(text)
        RETURNS text AS
    $func$
    SELECT extensions.unaccent('extensions.unaccent', $1)
    $func$  LANGUAGE sql IMMUTABLE PARALLEL SAFE;
""");
    await DatabaseSeeder.SeedAsync(dbContext);
}

app.UseCors(CorsSetup.FrontendPolicy);

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();

// Rate limits partition per authenticated user (or IP when anonymous), so they
// must run after authentication has resolved the principal.
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();
app.MapHub<ProductUpdatesHub>("/hubs/products");

app.Run();
