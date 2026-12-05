using System.Text.Json;
using System.Text.Json.Nodes;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class OpenApiEnumSchemaTests
{
    private static readonly int[] PriorityValues = [1, 2, 3, 4];
    private static readonly string[] PriorityNames = ["Low", "Normal", "High", "Critical"];
    [Theory]
    [InlineData(typeof(EventPriority), false)]
    [InlineData(typeof(EventPriority?), false)]
    [InlineData(typeof(EventPriority), true)]
    public async Task EnumMetadataPreservesNumericValuesNamesAndExistingExtensions(Type type, bool emptyCollections)
    {
        var marker = new JsonNodeExtension(JsonValue.Create("preserved")!);
        var schema = new OpenApiSchema { Extensions = new Dictionary<string, IOpenApiExtension> { ["x-existing"] = marker } };
        if (emptyCollections) { schema.Enum = []; schema.OneOf = []; }
        await TransformAsync(schema, type);
        Assert.Equal(PriorityValues, schema.Enum!.Select(value => value!.GetValue<int>()));
        var names = Assert.IsType<JsonNodeExtension>(schema.Extensions["x-enum-varnames"]);
        Assert.Equal(PriorityNames, Assert.IsType<JsonArray>(names.Node).Select(value => value!.GetValue<string>()));
        Assert.Same(marker, schema.Extensions["x-existing"]);
    }

    [Fact]
    public async Task MissingExtensionsAreCreatedForANumericEnum()
    {
        var schema = new OpenApiSchema();
        await TransformAsync(schema, typeof(EventPriority));
        Assert.NotNull(schema.Extensions);
        Assert.True(schema.Extensions.ContainsKey("x-enum-varnames"));
        Assert.Equal(4, schema.Enum!.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingEnumOrUnionDefinitionsRemainUntouched(bool union)
    {
        var schema = new OpenApiSchema();
        if (union) schema.OneOf = [new OpenApiSchema { Type = JsonSchemaType.Integer }];
        else schema.Enum = [JsonValue.Create(42)!];
        var originalEnum = schema.Enum;
        var originalUnion = schema.OneOf;
        await TransformAsync(schema, typeof(EventPriority));
        Assert.Same(originalEnum, schema.Enum);
        Assert.Same(originalUnion, schema.OneOf);
        Assert.Null(schema.Extensions);
    }

    [Fact]
    public async Task PrimitiveSchemaDoesNotAcquireEnumMetadata()
    {
        var schema = new OpenApiSchema { Type = JsonSchemaType.Integer };
        await TransformAsync(schema, typeof(int));
        Assert.Null(schema.Enum);
        Assert.Null(schema.Extensions);
        Assert.Equal(JsonSchemaType.Integer, schema.Type);
    }

    private static async Task TransformAsync(OpenApiSchema schema, Type type)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var context = new OpenApiSchemaTransformerContext
        {
            DocumentName = "v1",
            ParameterDescription = null,
            JsonTypeInfo = JsonSerializerOptions.Default.GetTypeInfo(type),
            JsonPropertyInfo = null,
            ApplicationServices = services
        };
        await new OpenApiEnumSchemaTransformer().TransformAsync(schema, context, CancellationToken.None);
    }
}
