namespace FieldEventManagement.Backend.Infrastructure;

public static class ApiRegistration
{
    public static void AddApiContracts(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
        services.AddOpenApi(options =>
        {
            options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
            options.AddSchemaTransformer<OpenApiEnumSchemaTransformer>();
        });
        services.AddGrpc();
        services.AddGrpcHealthChecks();
    }
}
