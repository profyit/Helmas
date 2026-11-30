using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public static class PushRegistration
{
    public static IServiceCollection AddPushFlow(this IServiceCollection services)
    {
        services.AddScoped<PushFallback>();
        services.AddScoped<PushSubscriptions>();
        services.AddSingleton<PushSecrets>();
        services.AddSingleton<IPushAddressResolver, PushAddressResolver>();
        services.AddSingleton<PushEndpointPolicy>();
        services.AddScoped<PushDeliveryStore>();
        services.AddScoped<PushDelivery>();
        services.AddOptions<PushOptions>().BindConfiguration("Push").ValidateOnStart();
        services.AddSingleton<IValidateOptions<PushOptions>, PushOptionsValidator>();
        services.AddHttpClient<IPushSender, PushSender>().RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(provider =>
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                ConnectCallback = provider.GetRequiredService<PushEndpointPolicy>().ConnectAsync
            });
        services.AddHostedService<PushDeliveryWorker>();
        return services;
    }
}
