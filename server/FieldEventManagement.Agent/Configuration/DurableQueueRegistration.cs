using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Agent.Sources.Brokers;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Configuration;

public static class DurableQueueRegistration
{
    public static void AddDurableQueue(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<QueueWakeup>();
        services.AddSingleton<DeliveryRetry>();
        services.AddScoped<IQueueStorageProbe, QueueStorageProbe>();
        services.AddScoped<QueueCapacity>();
        services.AddScoped<EventAdmission>();
        services.AddScoped<QueueDeliveryStore>();
        services.AddScoped<QueueMaintenance>();
        services.AddScoped<RestEventTransport>();
        services.AddScoped<GrpcEventTransport>();
        services.AddScoped<IEventTransport>(provider => provider.GetRequiredService<IOptions<DeliveryOptions>>().Value.Transport switch
        {
            DeliveryTransport.Grpc => provider.GetRequiredService<GrpcEventTransport>(),
            DeliveryTransport.Rest => provider.GetRequiredService<RestEventTransport>(),
            _ => throw new InvalidOperationException("Unsupported delivery transport.")
        });
        services.AddGrpcClient<FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient>((provider, options) => options.Address =
            new Uri(provider.GetRequiredService<IOptions<DeliveryOptions>>().Value.BackendUrl))
            .ConfigureChannel(options => { options.MaxRetryAttempts = 1; options.DisableResolverServiceConfig = true; })
            .AddCallCredentials(async (context, metadata, provider) => metadata.Add("Authorization", "Bearer " +
                await provider.GetRequiredService<MachineTokenCache>().GetAsync(context.CancellationToken)));
        services.AddHostedService<QueueForwardingWorker>();
        services.AddHostedService<QueueCleanupWorker>();
        services.AddAuthentication().AddScheme<OperatorAuthenticationOptions, OperatorAuthentication>(OperatorAuthentication.SchemeName,
            options => builder.Configuration.GetSection("OperatorAuthentication").Bind(options));
        services.AddOptions<OperatorAuthenticationOptions>(OperatorAuthentication.SchemeName)
            .Validate(value => value.ApiKeySha256.Length == 0 || value.ApiKeySha256.Length == IngestionLimits.Hash
                && value.ApiKeySha256.All(char.IsAsciiHexDigit) && !string.IsNullOrWhiteSpace(value.Id) && value.Id.Length <= 128,
                "OperatorAuthentication:ApiKeySha256 requires an operator ID and SHA-256 digest, or an empty digest to disable access.")
            .ValidateOnStart();
        services.AddAuthorizationBuilder().AddPolicy(OperatorAuthentication.PolicyName, policy =>
            policy.AddAuthenticationSchemes(OperatorAuthentication.SchemeName).RequireAuthenticatedUser());
        foreach (var section in new[] { "Mqtt", "Amqp" })
            services.AddOptions<BrokerAdapterOptions>(section).BindConfiguration(section)
                .Validate(value => !value.Enabled, section + ":Enabled must remain false; the listener is not implemented.").ValidateOnStart();
    }
}
