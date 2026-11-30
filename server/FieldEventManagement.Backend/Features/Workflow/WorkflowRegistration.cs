namespace FieldEventManagement.Backend.Features.Workflow;

public static class WorkflowRegistration
{
    public static IServiceCollection AddWorkflowFlow(this IServiceCollection services)
    {
        services.AddScoped<EventCommandService>();
        services.AddScoped<EventWorkflow>();
        services.AddScoped<AssignmentWorkflow>();
        services.AddScoped<WorkflowNotifications>();
        return services;
    }
}
