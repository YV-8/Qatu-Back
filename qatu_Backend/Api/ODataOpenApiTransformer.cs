using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using qatu_Backend.Api.Controllers;

namespace qatu_Backend.Api;

public sealed class ODataOpenApiTransformer : IOpenApiOperationTransformer
{
    public const int MaxTop = 100;

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.Description.HttpMethod != "GET" ||
            context.Description.ActionDescriptor is not ControllerActionDescriptor action ||
            action.MethodInfo.GetCustomAttribute<EnableQueryAttribute>() is not { } query ||
            !((action.ControllerTypeInfo.AsType() == typeof(ProductsController) && action.ActionName == nameof(ProductsController.Get)) ||
              (action.ControllerTypeInfo.AsType() == typeof(SellerProductsController) && action.ActionName == nameof(SellerProductsController.ListMine))))
        {
            return Task.CompletedTask;
        }

        operation.Parameters ??= [];
        Add("$filter", AllowedQueryOptions.Filter, JsonSchemaType.String,
            "Filter products using an OData expression.", JsonValue.Create("contains(Name,'Cafe')"));
        Add("$orderby", AllowedQueryOptions.OrderBy, JsonSchemaType.String,
            "Order results by one or more properties.", JsonValue.Create("Price desc"));
        Add("$select", AllowedQueryOptions.Select, JsonSchemaType.String,
            "Select properties to include in the response.", JsonValue.Create("ProductId,Name"));
        Add("$top", AllowedQueryOptions.Top, JsonSchemaType.Integer,
            $"Maximum number of results to return, up to {MaxTop}.", JsonValue.Create(10), MaxTop);
        Add("$skip", AllowedQueryOptions.Skip, JsonSchemaType.Integer,
            "Number of results to skip.", JsonValue.Create(0));
        Add("$count", AllowedQueryOptions.Count, JsonSchemaType.Boolean,
            "Include the total number of matching results.", JsonValue.Create(true));

        return Task.CompletedTask;

        void Add(string name, AllowedQueryOptions flag, JsonSchemaType type,
            string description, JsonNode? example, int? maximum = null)
        {
            if (!query.AllowedQueryOptions.HasFlag(flag) ||
                operation.Parameters.Any(parameter => parameter.Name == name && parameter.In == ParameterLocation.Query))
            {
                return;
            }

            operation.Parameters.Add(new OpenApiParameter
            {
                Name = name,
                In = ParameterLocation.Query,
                Description = description,
                Required = false,
                Example = example,
                Schema = new OpenApiSchema
                {
                    Type = type,
                    Minimum = type == JsonSchemaType.Integer ? "0" : null,
                    Maximum = maximum?.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            });
        }
    }
}
