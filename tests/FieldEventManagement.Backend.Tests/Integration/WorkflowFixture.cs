using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

public sealed class WorkflowFixture : IAsyncLifetime
{
    public SqlDatabaseFixture Database { get; } = new();
    public ServiceProvider Services { get; private set; } = null!;
    public EventActor Dispatcher { get; private set; } = null!;
    public EventActor Technician { get; private set; } = null!;
    public EventActor SecondTechnician { get; private set; } = null!;
    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Services = Provider();
        await using var database = Database.CreateContext();
        Dispatcher = new((await database.Users.SingleAsync(user => user.Email == Database.Demo.DispatcherEmail, CancellationToken.None)).Id, ActorRole.Dispatcher, true);
        Technician = new((await database.Users.SingleAsync(user => user.Email == Database.Demo.TechnicianEmail, CancellationToken.None)).Id, ActorRole.Technician, true);
        SecondTechnician = new((await database.Users.SingleAsync(user => user.Email == Database.Demo.SecondTechnicianEmail, CancellationToken.None)).Id, ActorRole.Technician, true);
    }
    public ServiceProvider Provider(IInterceptor? interceptor = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlServer(Database.ConnectionString, sql => sql.EnableRetryOnFailure(3)).UseOpenIddict();
            if (interceptor is not null) options.AddInterceptors(interceptor);
        });
        services.AddScoped<EventWorkflow>(); services.AddScoped<AssignmentWorkflow>();
        services.AddScoped<WorkflowNotifications>(); services.AddScoped<EventCommandService>();
        return services.BuildServiceProvider();
    }
    public async Task<Guid> CreateEventAsync()
    {
        await using var database = Database.CreateContext();
        var value = FieldEvent.Create(new(Guid.CreateVersion7(), Database.Demo.SourceId, Guid.NewGuid().ToString(), new string('a', 64), Database.Demo.AgentClientId),
            new("alarm", "Workflow event", "Private event description", "Private location", null, null, EventPriority.Normal, DateTimeOffset.Parse("2026-11-27T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture)), TimeProvider.System);
        database.Events.Add(value); await database.SaveChangesAsync(CancellationToken.None); return value.Id;
    }
    public async Task<EventCommand> CommandAsync(Guid id, EventCommandKind kind, string? technician = null, EventTrigger? trigger = null,
        EventPriority? priority = null, string? text = null, Guid? request = null)
    {
        await using var database = Database.CreateContext();
        var value = await database.Events.AsNoTracking().SingleAsync(value => value.Id == id, CancellationToken.None);
        var row = request is { } requestId ? await database.AssignmentRequests.AsNoTracking().SingleAsync(value => value.Id == requestId, CancellationToken.None) : null;
        return new(Guid.NewGuid(), Convert.ToBase64String(value.RowVersion), kind, technician, trigger, priority, text, request,
            row is null ? null : Convert.ToBase64String(row.RowVersion));
    }
    public async Task<CommandResult> ExecuteAsync(Guid id, EventActor actor, EventCommand command)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EventCommandService>().ExecuteAsync(id, actor, command, CancellationToken.None);
    }
    public async Task DisposeAsync() { await Services.DisposeAsync(); await Database.DisposeAsync(); }
}
