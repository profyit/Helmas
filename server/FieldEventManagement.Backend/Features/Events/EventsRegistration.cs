namespace FieldEventManagement.Backend.Features.Events;

public static class EventsRegistration
{
    public static IServiceCollection AddEventFlow(this IServiceCollection services)
    {
        services.AddScoped<NotificationAcknowledgements>();
        return services;
    }
}
