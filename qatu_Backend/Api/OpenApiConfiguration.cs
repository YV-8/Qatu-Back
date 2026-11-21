using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace qatu_Backend.Api;

public static class OpenApiConfiguration
{
    public const string SupabaseBearerScheme = "SupabaseJwt";
    public const string AuthErrorSchemaName = "AuthError";
    public const string RequiredRolesExtension = "x-required-roles";

    private const string RoleMatrix = """
        ## Role and permission matrix

        Roles are resolved from the database on every request. The token `sub`
        claim is matched against `Users.ExternalIdentityId`; no role is accepted
        from the client.

        * **Buyer**: any active user.
        * **Seller**: the user owns a `SellerProfile` with `Status = Approved`.
        * **Admin**: `Users.Role = Admin`.

        | Endpoint | Required role | Ownership rule |
        |---|---|---|
        | `GET /api/v1/Products`, `GET /api/v1/products/{productId}` | Public | — |
        | `POST /api/v1/auth/login` | Public | Returns `{ token, user }`; wrong credentials return `401 INVALID_CREDENTIALS` |
        | `POST /api/v1/auth/register` | Public | Proxies Supabase signup; `201 { requiresEmailConfirmation }`, duplicate email `409 EMAIL_ALREADY_EXISTS` |
        | `GET /api/v1/me` | Authenticated | Only the caller's own profile |
        | `GET /api/v1/seller/products`, `POST /api/v1/seller/products` | Seller | Only the caller's products |
        | `PUT /api/v1/seller/products/{productId}`, `PATCH /api/v1/seller/products/{productId}/status` | Seller | Foreign products return `404` |
        | `GET /api/v1/seller/dashboard` | Seller | Only the caller's workspace |
        | `* /api/v1/orders/**` | Buyer | Only the caller's orders; foreign orders return `404` (Orders module pending) |
        | `GET /api/v1/users`, `GET /api/v1/users/{userId}` | Admin | Full user list with `role`/`q`/`page`/`limit` filters |
        | `PATCH /api/v1/users/{userId}` | Admin | Role change; invalid values return `400 INVALID_ROLE`, unknown users `404 USER_NOT_FOUND` |
        | `GET /api/v1/seller-requests` | Admin | Seller-request list with `status`/`page`/`limit` filters |
        | `POST /api/v1/categories` | Admin | Creates a category; duplicate names return `409 CATEGORY_ALREADY_EXISTS` |
        | `GET /api/v1/dashboard/stats` | Admin | Marketplace metrics (`buyers`, `sellers`, `products`, `clients`) |
        | `GET /api/v1/admin/metrics/users` | Admin | `{ activeSellers, registeredUsers, buyersWithOrders }` |
        | `POST /api/v1/ratings` | Buyer | Rates an owned ordered item; a second rating returns `409 ALREADY_RATED`, a foreign item `404 ORDER_ITEM_NOT_FOUND` |
        | `GET /api/v1/products/{productId}/rating-eligibility` | Buyer | Returns `{ productId, canRate, existingRating }` for the caller |
        | `POST /api/v1/seller-reviews` | Buyer | Reviews a seller from an owned order; a second review returns `409 ALREADY_REVIEWED`, a foreign order `404 ORDER_NOT_FOUND` |

        ### Rate limits

        Sensitive endpoints partition per authenticated user (`sub`), falling back
        to the caller IP for anonymous traffic. Exceeding a window returns `429`
        with a `Retry-After` header and the standard error envelope.

        | Policy | Default limit | Endpoints |
        |---|---|---|
        | `comments` | 5/min | comments (module pending) |
        | `orders` | 10/min | orders (module pending) |
        | `support` | 5/min | support (module pending) |
        | `seller-requests` | 10/min | `/api/v1/seller-requests` |
        | `auth-login` | 10/min | `POST /api/v1/auth/login` |
        | `auth-register` | 5/min | `POST /api/v1/auth/register` |

        Limits are configuration driven (`RateLimiting:*` in `appsettings`).
        Every response except OpenAPI/Swagger also carries `X-Content-Type-Options`,
        `X-Frame-Options`, `Referrer-Policy`, `Content-Security-Policy`,
        `Cross-Origin-Resource-Policy` and `Permissions-Policy`.

        A suspended account (`Users.IsActive = false`) or a suspended seller
        profile receives `403 ACCOUNT_SUSPENDED` even with a valid token. A caller
        without the required role receives `403 FORBIDDEN_ROLE`.

        ```json
        {
          "error": {
            "code": "ACCOUNT_SUSPENDED",
            "message": "The account is suspended.",
            "requestId": "0HN7..."
          }
        }
        ```
        """;

    public static void Configure(OpenApiOptions options)
    {
        options.AddOperationTransformer<ODataOpenApiTransformer>();
        options.AddOperationTransformer<RoleSecurityOperationTransformer>();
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
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Supabase access token (JWT)."
                };
            document.Components.Schemas ??=
                new Dictionary<string, IOpenApiSchema>();
            document.Components.Schemas[AuthErrorSchemaName] = BuildAuthErrorSchema();

            if (document.Info is not null)
            {
                document.Info.Description =
                    $"{RoleMatrix.TrimEnd()}\n\n{document.Info.Description}";
            }

            return Task.CompletedTask;
        });
    }

    private static OpenApiSchema BuildAuthErrorSchema() =>
        new()
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string> { "error" },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["error"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Required = new HashSet<string> { "code", "message", "requestId" },
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["code"] = new OpenApiSchema
                        {
                            Type = JsonSchemaType.String,
                            Description =
                                "FORBIDDEN_ROLE, ACCOUNT_SUSPENDED or RATE_LIMITED."
                        },
                        ["message"] = new OpenApiSchema
                        {
                            Type = JsonSchemaType.String
                        },
                        ["requestId"] = new OpenApiSchema
                        {
                            Type = JsonSchemaType.String
                        }
                    }
                }
            }
        };
}
