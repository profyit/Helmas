namespace FieldEventManagement.Backend.Features.Realtime;

public static class RealtimeRegistration
{
    public static IServiceCollection AddRealtimeFlow(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<PresencePublisher>();
        services.AddOptions<PresenceOptions>().BindConfiguration("Presence")
            .Validate(value => value.RefreshInterval > TimeSpan.Zero && value.RefreshInterval.TotalMilliseconds < uint.MaxValue,
                "Presence:RefreshInterval must be positive and fit the timer range.").ValidateOnStart();
        services.AddHostedService<PresenceMonitor>();
        services.AddSingleton<EventConnections>();
        services.AddScoped<LiveRecipients>();
        return services;
    }
}
