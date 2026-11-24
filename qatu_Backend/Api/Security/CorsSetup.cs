namespace qatu_Backend.Api.Security;

/// <summary>
/// Registers the CORS policy used by the SPA. Only the origins configured for
/// the current environment are allowed, and <c>Retry-After</c> is exposed so
/// browsers can read it from 429 responses.
/// </summary>
public static class CorsSetup
{
    public const string FrontendPolicy = "Frontend";

    public const string RetryAfterHeader = "Retry-After";

    public static IServiceCollection AddQatuCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var allowedOrigins = configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];

        services.AddCors(options =>
            options.AddPolicy(FrontendPolicy, policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy.WithOrigins(allowedOrigins);
                }

                policy
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders(RetryAfterHeader);
            }));

        return services;
    }
}
