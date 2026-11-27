using FieldEventManagement.Backend.Features.Ingestion;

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
        services.AddSingleton<EventConnections>();
        services.AddScoped<LiveRecipients>();
        services.AddScoped<OutboxStore>();
        services.AddScoped<OutboxDispatcher>();
        services.AddOptions<OutboxOptions>().BindConfiguration("Outbox")
            .Validate(value => value.ScanInterval > TimeSpan.Zero && value.ScanInterval.TotalMilliseconds < uint.MaxValue,
                "Outbox:ScanInterval must fit the positive timer range.")
            .Validate(value => value.SendTimeout > TimeSpan.Zero && value.LeaseDuration > value.SendTimeout
                && value.LeaseDuration.TotalMilliseconds < int.MaxValue,
                "Outbox:LeaseDuration must exceed positive Outbox:SendTimeout and fit the timer range.")
            .Validate(value => value.MaxAttempts > 0 && value.RetryBaseDelay > TimeSpan.Zero
                && value.RetryMaxDelay >= value.RetryBaseDelay && value.RetryMaxDelay.TotalMilliseconds < uint.MaxValue,
                "Outbox:MaxAttempts and ordered Outbox:RetryBaseDelay/Outbox:RetryMaxDelay must be positive and bounded.").ValidateOnStart();
        services.AddHostedService<OutboxWorker>();
    }
}
