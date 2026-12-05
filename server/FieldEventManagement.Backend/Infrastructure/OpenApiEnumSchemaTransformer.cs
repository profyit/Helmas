using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FieldEventManagement.Backend.Infrastructure;

/// <summary>
/// ASP.NET Core describes an enum used as a number as a bare integer schema, so the pinned
/// OpenAPI generator can only emit an untyped <c>number</c>. Attach the serialized values and
/// their names so enums stay typed end-to-end without a string enum converter.
/// </summary>
public sealed class OpenApiEnumSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (!type.IsEnum || HasEnumDefinition(schema)) return Task.CompletedTask;
        PopulateEnum(schema, type);
        return Task.CompletedTask;
    }

    private static bool HasEnumDefinition(OpenApiSchema schema) => schema.Enum is { Count: > 0 } || schema.OneOf is { Count: > 0 };

    private static void PopulateEnum(OpenApiSchema schema, Type type)
    {
        var values = new List<JsonNode>();
        var names = new JsonArray();
        foreach (var value in Enum.GetValues(type))
        {
            values.Add(JsonSerializer.SerializeToNode(value)!);
            names.Add(JsonValue.Create(value.ToString()));
        }
        schema.Enum = values;
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions["x-enum-varnames"] = new JsonNodeExtension(names);
    }
}
