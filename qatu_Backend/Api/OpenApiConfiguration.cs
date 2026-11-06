using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace qatu_Backend.Api;

public static class OpenApiConfiguration
{
    private const string SupabaseBearerScheme = "SupabaseJwt";

    public static void Configure(OpenApiOptions options)
    {
        options.AddOperationTransformer<ODataOpenApiTransformer>();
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
    }
}
