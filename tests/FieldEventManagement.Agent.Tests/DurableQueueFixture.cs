using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

public sealed class DurableQueueFixture : IAsyncLifetime
{
    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), $"field-events-durable-{Guid.NewGuid():N}.db");
    public QueueClock Clock { get; } = new();
    public TestQueueStorage Storage { get; } = new();
    public DeliveryOptions Options { get; } = new()
    {
        BackendUrl = "https://backend.invalid",
        Transport = DeliveryTransport.Rest,
        MaxConcurrency = 2,
        MaxAttempts = 20,
        Timeout = TimeSpan.FromSeconds(2),
        LeaseDuration = TimeSpan.FromSeconds(30),
        MaxOutstandingItems = 100,
        MaxBodyBytes = 32768,
        MaxOutstandingPayloadBytes = 65536,
        MaxStorageBytes = 1048576,
        MinFreeDiskBytes = 1024,
        DeliveredPayloadRetention = TimeSpan.FromDays(7),
        CleanupInterval = TimeSpan.FromMinutes(5),
        ScanInterval = TimeSpan.FromMilliseconds(20),
        RetryBaseDelay = TimeSpan.FromMilliseconds(20),
        RetryMaxDelay = TimeSpan.FromMilliseconds(40)
    };
    public ServiceProvider Services { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Services = CreateServices();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentDbContext>().Database.MigrateAsync(CancellationToken.None);
    }

    public ServiceProvider CreateServices(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IOptions<DeliveryOptions>>(Microsoft.Extensions.Options.Options.Create(Options));
        services.AddSingleton<IQueueStorageProbe>(Storage);
        services.AddSingleton<QueueWakeup>();
        services.AddSingleton<DeliveryRetry>();
        services.AddScoped<QueueCapacity>();
        services.AddScoped<EventAdmission>();
        services.AddScoped<QueueDeliveryStore>();
        services.AddScoped<QueueMaintenance>();
        services.AddDbContext<AgentDbContext>(options => options.UseSqlite($"Data Source={DatabasePath};Pooling=False;Default Timeout=2"));
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    public async Task DisposeAsync()
    {
        await Services.DisposeAsync();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(DatabasePath + suffix);
    }
}

public sealed class QueueClock : TimeProvider
{
    private long ticks = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero).UtcTicks;
    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
    public void Advance(TimeSpan duration) => Interlocked.Add(ref ticks, duration.Ticks);
}

public sealed class TestQueueStorage : IQueueStorageProbe
{
    public long Bytes { get; set; }
    public long FreeBytes { get; set; } = long.MaxValue;
    public bool Throw { get; set; }
    public Task<StorageMeasurement> MeasureAsync(CancellationToken cancellationToken) => Throw ? throw new IOException("Injected disk failure") : Task.FromResult(new StorageMeasurement(Bytes, FreeBytes));
}
