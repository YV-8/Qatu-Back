using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using qatu_Backend.Api.Security;

namespace qatu_Backend.Api;

public sealed class RoleSecurityOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var roleAttribute = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<AuthorizeRolesAttribute>()
            .FirstOrDefault();

        var hasAuthorize = roleAttribute is not null ||
            context.Description.ActionDescriptor.EndpointMetadata
                .OfType<Microsoft.AspNetCore.Authorization.IAuthorizeData>()
                .Any();

        if (!hasAuthorize)
        {
            return Task.CompletedTask;
        }

        if (roleAttribute is not null)
        {
            var roles = roleAttribute.RequiredRoles
                .Select(role => role.ToString())
                .ToArray();

            operation.AddExtension(
                OpenApiConfiguration.RequiredRolesExtension,
                new JsonNodeExtension(JsonSerializer.SerializeToNode(roles)!));

            operation.Description =
                $"{operation.Description}\n\nRequired role(s): {string.Join(", ", roles)}."
                    .TrimStart();
        }

        operation.Security =
        [
            new OpenApiSecurityRequirement
            {
                [
                    new OpenApiSecuritySchemeReference(
                        OpenApiConfiguration.SupabaseBearerScheme,
                        context.Document)
                ] = new List<string>()
            }
        ];

        operation.Responses ??= new OpenApiResponses();
        AddErrorResponse("401", "Missing or invalid Supabase access token.");
        AddErrorResponse("403", "The caller's role or account status rejected the request.");

        return Task.CompletedTask;

        void AddErrorResponse(string statusCode, string description)
        {
            if (operation.Responses.ContainsKey(statusCode))
            {
                return;
            }

            operation.Responses[statusCode] = new OpenApiResponse
            {
                Description = description,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchemaReference(
                            OpenApiConfiguration.AuthErrorSchemaName,
                            context.Document)
                    }
                }
            };
        }
    }
}
