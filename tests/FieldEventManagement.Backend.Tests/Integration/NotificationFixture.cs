using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Events;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Tests.Integration;

public sealed class NotificationFixture : IAsyncLifetime
{
    public SqlDatabaseFixture Database { get; } = new();
    public AuthenticationClock Clock { get; } = new();
    public ServiceProvider Services { get; private set; } = null!;
    public RecordingHub Hub { get; } = new();
    public RecordingPushSender Sender { get; } = new();
    public DbCommandInterceptor? CommandInterceptor { get; init; }
    public PushOptions Push { get; } = PushTestData.Options();
    public OutboxOptions Outbox { get; } = new()
    {
        AcknowledgementTimeout = TimeSpan.FromSeconds(5),
        ScanInterval = TimeSpan.FromSeconds(1),
        SendTimeout = TimeSpan.FromSeconds(5),
        LeaseDuration = TimeSpan.FromSeconds(30),
        RetryBaseDelay = TimeSpan.FromSeconds(1),
        RetryMaxDelay = TimeSpan.FromSeconds(60),
        MaxAttempts = 3
    };
    public string DispatcherId { get; private set; } = "";
    public string TechnicianId { get; private set; } = "";
    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<TimeProvider>(Clock); services.AddSingleton(Options.Create(Push)); services.AddSingleton(Options.Create(Outbox));
        services.AddSingleton(Options.Create(new FieldEventManagement.Backend.Authentication.AuthenticationOptions { SessionLifetime = TimeSpan.FromDays(7), SpaClientId = Database.Demo.SpaClientId }));
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlServer(Database.ConnectionString, sql => sql.EnableRetryOnFailure(3)).UseOpenIddict();
            if (CommandInterceptor is { } interceptor) options.AddInterceptors(interceptor);
        });
        services.AddIdentityCore<AppUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>();
        services.AddOpenIddict().AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AppDbContext>());
        services.AddScoped<HumanSessions>(); services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<PushSecrets>(); services.AddSingleton<IPushAddressResolver, PublicTestResolver>(); services.AddSingleton<PushEndpointPolicy>();
        services.AddScoped<PushSubscriptions>(); services.AddScoped<PushDelivery>(); services.AddScoped<PushDeliveryStore>(); services.AddScoped<PushFallback>();
        services.AddScoped<NotificationAcknowledgements>(); services.AddScoped<OutboxStore>(); services.AddScoped<OutboxDispatcher>();
        services.AddSingleton<EventConnections>(); services.AddScoped<LiveRecipients>(); services.AddScoped<PresencePublisher>();
        services.AddSingleton<IHubContext<EventHub, IEventClient>>(Hub); services.AddSingleton<IPushSender>(Sender);
        Services = services.BuildServiceProvider(validateScopes: true);
        await using var database = Database.CreateContext();
        DispatcherId = (await database.Users.SingleAsync(value => value.Email == Database.Demo.DispatcherEmail, CancellationToken.None)).Id;
        TechnicianId = (await database.Users.SingleAsync(value => value.Email == Database.Demo.TechnicianEmail, CancellationToken.None)).Id;
    }
    public async Task<ClaimsPrincipal> SessionAsync(string userId, string role)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity("fixture", OpenIddictConstants.Claims.Name, OpenIddictConstants.Claims.Role));
        principal.SetClaim(OpenIddictConstants.Claims.Subject, userId); principal.SetClaim(OpenIddictConstants.Claims.Role, role);
        await using var scope = Services.CreateAsyncScope();
        principal.SetAuthorizationId(await scope.ServiceProvider.GetRequiredService<HumanSessions>().CreateAsync(principal, CancellationToken.None));
        principal.SetExpirationDate(Clock.GetUtcNow() + TimeSpan.FromHours(1)); return principal;
    }
    public async Task<(Guid Notification, Guid Work)> SeedAsync(string userId)
    {
        await using var database = Database.CreateContext();
        await database.OutboxMessages.ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.Completed), CancellationToken.None);
        await database.NotificationDeliveries.ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, NotificationDeliveryStage.Failed), CancellationToken.None);
        foreach (var connection in Services.GetRequiredService<EventConnections>().Snapshot()) Services.GetRequiredService<EventConnections>().Remove(connection.Key);
        await database.PushSubscriptions.ExecuteUpdateAsync(setters => setters.SetProperty(value => value.IsEnabled, false), CancellationToken.None);
        Hub.Received.Clear(); Hub.OnNotification = null; Sender.Calls.Clear(); Sender.Handler = null;
        var notification = new UserNotification
        {
            UserId = userId,
            OperationId = Guid.NewGuid(),
            Kind = NotificationKind.EventCreated,
            Title = "Update",
            Message = "Generic update",
            CreatedAtUtc = Clock.GetUtcNow()
        };
        database.UserNotifications.Add(notification);
        var work = new OutboxMessage
        {
            WorkKind = OutboxWorkKind.NotificationDelivery,
            NotificationId = notification.Id,
            OperationId = notification.OperationId,
            NextAttemptAtUtc = Clock.GetUtcNow()
        };
        database.OutboxMessages.Add(work); await database.SaveChangesAsync(CancellationToken.None); return (notification.Id, work.Id);
    }
    public async Task<PushSubscription> SubscriptionAsync(ClaimsPrincipal principal, string suffix)
    {
        var input = PushTestData.Enrollment(suffix); var secrets = Services.GetRequiredService<PushSecrets>();
        var userId = principal.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var value = new PushSubscription
        {
            UserId = userId,
            DeviceId = suffix,
            Endpoint = secrets.Protect(input.Endpoint),
            P256dh = secrets.Protect(input.P256dh),
            Auth = secrets.Protect(input.Auth),
            EndpointHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input.Endpoint))),
            CreatedAtUtc = Clock.GetUtcNow(),
            UpdatedAtUtc = Clock.GetUtcNow()
        };
        await using var database = Database.CreateContext(); database.PushSubscriptions.Add(value);
        database.PushSessionBindings.Add(new() { SubscriptionId = value.Id, SessionId = principal.GetAuthorizationId()!, UserId = userId, CreatedAtUtc = Clock.GetUtcNow() });
        await database.SaveChangesAsync(CancellationToken.None); return value;
    }
    public async Task DisposeAsync() { await Services.DisposeAsync(); await Database.DisposeAsync(); }
}
public static class PushTestData
{
    public static PushOptions Options()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); var values = key.ExportParameters(true);
        return new()
        {
            Enabled = true,
            Subject = "mailto:tests@example.com",
            PublicKey = Public(values),
            PrivateKey = WebEncoders.Base64UrlEncode(values.D!),
            AllowedProviderDomains = ["fcm.googleapis.com"],
            SendTimeout = TimeSpan.FromSeconds(5),
            TimeToLiveSeconds = 300,
            MaximumSubscriptionsPerUser = 10
        };
    }
    public static PushEnrollment Enrollment(string suffix)
    {
        using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return new("https://fcm.googleapis.com/fixture/" + suffix, Public(key.ExportParameters(false)), WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(PushEndpointPolicy.AuthBytes)), suffix);
    }
    private static string Public(ECParameters key) => WebEncoders.Base64UrlEncode([PushEndpointPolicy.UncompressedPoint, .. key.Q.X!, .. key.Q.Y!]);
}
public sealed class PublicTestResolver : IPushAddressResolver
{
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) => Task.FromResult(new[] { IPAddress.Parse("8.8.8.8") });
}
public sealed class RecordingPushSender : IPushSender
{
    public ConcurrentQueue<(Guid Subscription, Guid Notification, Guid? EventId)> Calls { get; } = new();
    public Func<PushSubscription, Guid, CancellationToken, Task<PushSendResult>>? Handler { get; set; }
    public Task<PushSendResult> SendAsync(PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
    { Calls.Enqueue((subscription.Id, notification.Id, notification.EventId)); return Handler?.Invoke(subscription, notification.Id, cancellationToken) ?? Task.FromResult(new PushSendResult(PushOutcome.Accepted)); }
}
public sealed class RecordingHub : IHubContext<EventHub, IEventClient>, IHubClients<IEventClient>, IEventClient
{
    private int presenceChanges;
    public int PresenceChanges => Volatile.Read(ref presenceChanges);
    public ConcurrentQueue<NotificationMessage> Received { get; } = new();
    public Func<NotificationMessage, Task>? OnNotification { get; set; }
    public IHubClients<IEventClient> Clients => this;
    IGroupManager IHubContext<EventHub, IEventClient>.Groups => throw new NotSupportedException();
    public IEventClient All => this;
    public IEventClient AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
    public IEventClient Client(string connectionId) => this;
    IEventClient IHubClients<IEventClient>.Clients(IReadOnlyList<string> connectionIds) => this;
    public IEventClient Group(string groupName) => this;
    public IEventClient GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
    public IEventClient Groups(IReadOnlyList<string> groupNames) => this;
    public IEventClient User(string userId) => this;
    public IEventClient Users(IReadOnlyList<string> userIds) => this;
    public Task EventInvalidated(EventInvalidation message) => Task.CompletedTask;
    public Task PresenceChanged() { Interlocked.Increment(ref presenceChanges); return Task.CompletedTask; }
    public Task NotificationReceived(NotificationMessage message) { Received.Enqueue(message); return OnNotification?.Invoke(message) ?? Task.CompletedTask; }
}
