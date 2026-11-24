namespace qatu_Backend.Api.Security;

/// <summary>
/// Adds defensive response headers to every API response. The OpenAPI document
/// and Swagger UI are skipped because a restrictive CSP breaks their assets.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private static readonly PathString[] ExcludedPaths =
    [
        new("/swagger"),
        new("/openapi")
    ];

    public Task InvokeAsync(HttpContext context)
    {
        if (!IsExcluded(context.Request.Path))
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["X-Permitted-Cross-Domain-Policies"] = "none";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            headers["Content-Security-Policy"] =
                "default-src 'none'; frame-ancestors 'none'";
            headers["Permissions-Policy"] =
                "geolocation=(), microphone=(), camera=()";
        }

        return next(context);
    }

    private static bool IsExcluded(PathString path) =>
        ExcludedPaths.Any(excluded => path.StartsWithSegments(excluded));
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseQatuSecurityHeaders(
        this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();
}
