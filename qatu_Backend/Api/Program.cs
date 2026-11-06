using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.Diagnostics;
using System.Text.Json.Serialization;
using qatu_Backend.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.OData.ModelBuilder;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.DataAccess.Seeding;
using qatu_Backend.Domain.Interfaces;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
const string SupabaseBearerScheme = "SupabaseJwt";

var odataModelBuilder = new ODataConventionModelBuilder();
odataModelBuilder.ComplexType<CategoryDto>();
var productsEntitySet = odataModelBuilder.EntitySet<ProductListItemDto>("products");
productsEntitySet.EntityType.HasKey(product => product.ProductId);
var odataModel = odataModelBuilder.GetEdmModel();

builder.Services.AddSingleton<ICurrentSellerProvider, SeededSellerProvider>();
builder.Services.AddControllers(options =>
{
    options.Filters.Add(
        new Microsoft.AspNetCore.Mvc.ProducesAttribute("application/json"));
}).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
}).AddOData(options =>
{
    options
        .Select()
        .Filter()
        .OrderBy()
        .Count()
        .SetMaxTop(100)
        .AddRouteComponents("api/v1", odataModel);
});
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??=
            new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SupabaseBearerScheme] =
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                In = ParameterLocation.Header,
                Description = "Supabase access token (HS256 JWT)."
            };

        if (document.Paths is null)
        {
            return Task.CompletedTask;
        }

        foreach (var path in document.Paths)
        {
            if (!path.Key.StartsWith("/api/v1/seller", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var operation in path.Value.Operations?.Values
                ?? Enumerable.Empty<OpenApiOperation>())
            {
                operation.Security =
                [
                    new OpenApiSecurityRequirement
                    {
                        [
                            new OpenApiSecuritySchemeReference(
                                SupabaseBearerScheme, document)
                        ] = new List<string>()
                    }
                ];
            }
        }

        return Task.CompletedTask;
    });
});

var authConfiguration = builder.Configuration.GetSection("Auth");
var jwtSecret = authConfiguration["JwtSecret"];

if (string.IsNullOrWhiteSpace(jwtSecret))
{
    throw new InvalidOperationException(
        "Auth:JwtSecret must be configured to validate Supabase access tokens.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = authConfiguration["Issuer"],
            ValidAudience = authConfiguration["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ISellerDashboardService, SellerDashboardService>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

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
        CREATE EXTENSION IF NOT EXISTS unaccent;
        CREATE OR REPLACE FUNCTION public.f_unaccent(text)
            RETURNS text AS
        $func$
        SELECT public.unaccent('public.unaccent', $1)
        $func$  LANGUAGE sql IMMUTABLE PARALLEL SAFE;
    """);
    await DatabaseSeeder.SeedAsync(dbContext);
}

app.UseCors("Frontend");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();