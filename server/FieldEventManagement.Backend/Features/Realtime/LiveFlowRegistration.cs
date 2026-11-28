using FieldEventManagement.Backend.Features.Ingestion;
using FieldEventManagement.Backend.Features.Push;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Realtime;

public static class LiveFlowRegistration
{
    public static void AddLiveEventFlow(this IServiceCollection services)
    {
        services.AddScoped<EventIngestionService>();
        services.AddScoped<Workflow.EventCommandService>();
        services.AddScoped<Workflow.EventWorkflow>();
        services.AddScoped<Workflow.AssignmentWorkflow>();
        services.AddScoped<Workflow.WorkflowNotifications>();
        services.AddOptions<IngestionOptions>().BindConfiguration("Ingestion")
            .Validate(value => value.MaxBodyBytes > 0, "Ingestion:MaxBodyBytes must be positive.").ValidateOnStart();
        services.AddOptions<Grpc.AspNetCore.Server.GrpcServiceOptions>().Configure<Microsoft.Extensions.Options.IOptions<IngestionOptions>>(
            (grpc, settings) => grpc.MaxReceiveMessageSize = settings.Value.MaxBodyBytes);
        services.AddSignalR();
        services.AddScoped<PresencePublisher>();
        services.AddOptions<PresenceOptions>().BindConfiguration("Presence")
            .Validate(value => value.RefreshInterval > TimeSpan.Zero && value.RefreshInterval.TotalMilliseconds < uint.MaxValue,
                "Presence:RefreshInterval must be positive and fit the timer range.").ValidateOnStart();
        services.AddHostedService<PresenceMonitor>();
        services.AddScoped<NotificationAcknowledgements>();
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
        services.AddSingleton<EventConnections>();
        services.AddScoped<LiveRecipients>();
        services.AddScoped<OutboxStore>();
        services.AddScoped<OutboxDispatcher>();
        services.AddOptions<OutboxOptions>().BindConfiguration("Outbox")
            .Validate(value => value.AcknowledgementTimeout > TimeSpan.Zero && value.AcknowledgementTimeout.TotalMilliseconds < int.MaxValue,
                "Outbox:AcknowledgementTimeout must be positive and fit the timer range.")
            .Validate(value => value.ScanInterval > TimeSpan.Zero && value.ScanInterval.TotalMilliseconds < uint.MaxValue,
                "Outbox:ScanInterval must fit the positive timer range.")
            .Validate(value => value.SendTimeout > TimeSpan.Zero && value.LeaseDuration > value.SendTimeout
                && value.LeaseDuration.TotalMilliseconds < int.MaxValue,
                "Outbox:LeaseDuration must exceed positive Outbox:SendTimeout and fit the timer range.")
            .Validate<IOptions<PushOptions>>((value, push) => !push.Value.Enabled || value.LeaseDuration > push.Value.SendTimeout,
                "Outbox:LeaseDuration must exceed Push:SendTimeout.")
            .Validate(value => value.MaxAttempts > 0 && value.RetryBaseDelay > TimeSpan.Zero
                && value.RetryMaxDelay >= value.RetryBaseDelay && value.RetryMaxDelay.TotalMilliseconds < uint.MaxValue,
                "Outbox:MaxAttempts and ordered Outbox:RetryBaseDelay/Outbox:RetryMaxDelay must be positive and bounded.").ValidateOnStart();
        services.AddHostedService<OutboxWorker>();
    }
}
