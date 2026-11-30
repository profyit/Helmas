using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Ingestion;

public static class IngestionRegistration
{
    public static IServiceCollection AddIngestionFlow(this IServiceCollection services)
    {
        services.AddScoped<EventIngestionService>();
        services.AddOptions<IngestionOptions>().BindConfiguration("Ingestion")
            .Validate(value => value.MaxBodyBytes > 0, "Ingestion:MaxBodyBytes must be positive.").ValidateOnStart();
        services.AddOptions<Grpc.AspNetCore.Server.GrpcServiceOptions>().Configure<IOptions<IngestionOptions>>(
            (grpc, settings) => grpc.MaxReceiveMessageSize = settings.Value.MaxBodyBytes);
        return services;
    }
}
