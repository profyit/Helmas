using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Backend.Tests.Integration;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Persistence")]
public sealed class StandaloneSqliteTests : IAsyncLifetime
{
    private const string Issuer = "https://localhost:5001/";
    private const string Password = "Aa1!isolated-sqlite-test";
    private readonly string path = Path.Combine(Path.GetTempPath(), $"helmas-backend-{Guid.NewGuid():N}.db");
    private readonly string secret = Guid.NewGuid().ToString("N");
    private WebApplicationFactory<Program> factory = null!;
    public Task InitializeAsync() { factory = CreateFactory(); return Task.CompletedTask; }
    private SqliteAppDbContext Database() => new(new DbContextOptionsBuilder<SqliteAppDbContext>().UseSqlite($"Data Source={path};Pooling=False;Default Timeout=30").UseOpenIddict().Options);
    private WebApplicationFactory<Program> CreateFactory() => new SqliteFactory(this);
    private sealed class SqliteFactory(StandaloneSqliteTests owner) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseEnvironment("Development").ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Backend:DatabaseProvider"] = "2",
            ["Backend:SqlConnectionString"] = "",
            ["Backend:SqliteConnectionString"] = $"Data Source={owner.path};Pooling=False;Default Timeout=30",
            ["Backend:AllowedOrigins:0"] = "https://client.tests.localhost",
            ["Database:ApplyMigrationsOnStartup"] = "true",
            ["Authentication:Issuer"] = Issuer,
            ["Authentication:SpaOrigin"] = "https://client.tests.localhost",
            ["Authentication:SpaClientId"] = "sqlite-client",
            ["Demo:Enabled"] = "true",
            ["Demo:DispatcherEmail"] = "dispatcher@tests.localhost",
            ["Demo:DispatcherPassword"] = Password,
            ["Demo:TechnicianEmail"] = "technician@tests.localhost",
            ["Demo:TechnicianPassword"] = Password,
            ["Demo:SecondTechnicianEmail"] = "second@tests.localhost",
            ["Demo:SecondTechnicianPassword"] = Password,
            ["Demo:AgentClientId"] = "sqlite-agent",
            ["Demo:AgentClientSecret"] = owner.secret,
            ["Demo:SourceId"] = "sqlite-source",
            ["Demo:SourceDisplayName"] = "SQLite source",
            ["Demo:SpaClientId"] = "sqlite-client",
            ["Demo:SpaRedirectUri"] = "https://client.tests.localhost/auth/callback",
            ["Demo:SpaPostLogoutRedirectUri"] = "https://client.tests.localhost/",
            ["Outbox:ScanInterval"] = "00:10:00"
        }));
    }
    private HttpClient Browser() => factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Issuer), AllowAutoRedirect = false });

    [Fact]
    public async Task FreshSqliteHostSupportsAuthenticationIngestionWorkflowAndRestart()
    {
        using var machine = Browser();
        using var health = await machine.GetAsync("health/ready", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        using var credentials = new FormUrlEncodedContent(new Dictionary<string, string>
        { ["grant_type"] = "client_credentials", ["client_id"] = "sqlite-agent", ["client_secret"] = secret, ["scope"] = "events.ingest" });
        using var issued = await machine.PostAsync("connect/token", credentials, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var token = await issued.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        machine.DefaultRequestHeaders.Authorization = new("Bearer", token.GetProperty("access_token").GetString());
        var payload = new EventPayload { SchemaVersion = 1, SourceId = "sqlite-source", ExternalEventId = Guid.NewGuid().ToString(), Type = "poc", Title = "SQLite presentation", Priority = Contracts.EventPriority.High, OccurredAtUtc = "2026-12-05T10:00:00Z" };
        var envelope = new DeliveryEnvelope(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        using var created = await machine.PostAsJsonAsync("api/v1/ingestion/events", envelope, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receipt = await created.Content.ReadFromJsonAsync<BackendReceipt>(CancellationToken.None);
        using var replay = await machine.PostAsJsonAsync("api/v1/ingestion/events", envelope, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var human = Browser();
        await HumanAsync(human);
        await using var database = Database();
        var value = await database.Events.SingleAsync(CancellationToken.None);
        var originalVersion = Convert.ToBase64String(value.RowVersion);
        var technician = await database.Users.SingleAsync(user => user.Email == "technician@tests.localhost", CancellationToken.None);
        var command = new EventCommand(Guid.NewGuid(), originalVersion, EventCommandKind.Assign, TechnicianId: technician.Id);
        using var assigned = await human.PostAsJsonAsync($"api/v1/events/{value.Id}/commands", command, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        using var duplicate = await human.PostAsJsonAsync($"api/v1/events/{value.Id}/commands", command, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        using var stale = await human.PostAsJsonAsync($"api/v1/events/{value.Id}/commands", command with { OperationId = Guid.NewGuid() }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var list = await human.GetAsync("api/v1/events?sort=UpdatedAtUtc", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        await database.Entry(value).ReloadAsync(CancellationToken.None);
        Assert.NotEqual(originalVersion, Convert.ToBase64String(value.RowVersion));
        Assert.Equal(EventStatus.Assigned, value.Status);
        Assert.Single(await database.CommandReceipts.ToArrayAsync(CancellationToken.None));
        Assert.Equal(2, await database.EventHistory.CountAsync(CancellationToken.None));
        await factory.DisposeAsync();
        factory = CreateFactory();
        using var restarted = Browser();
        using var ready = await restarted.GetAsync("health/ready", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        await using var verification = Database();
        Assert.Equal(receipt!.EventId, (await verification.Events.SingleAsync(CancellationToken.None)).Id);
        Assert.Equal(3, await verification.Users.CountAsync(CancellationToken.None));
        Assert.Empty(await verification.Database.GetPendingMigrationsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SqliteBulkLeaseVersionsFenceOldSnapshotsAndStaleCompletion()
    {
        using var host = Browser();
        var clock = new AuthenticationClock();
        await using var first = Database();
        var row = new OutboxMessage { WorkKind = OutboxWorkKind.LiveInvalidation, Audience = "dispatchers", OperationId = Guid.NewGuid(), NextAttemptAtUtc = clock.GetUtcNow(), PayloadJson = "{}" };
        first.OutboxMessages.Add(row);
        await first.SaveChangesAsync(CancellationToken.None);
        var snapshot = row.RowVersion.ToArray();
        var options = Options.Create(new OutboxOptions { MaxAttempts = 3, LeaseDuration = TimeSpan.FromSeconds(30), RetryBaseDelay = TimeSpan.FromSeconds(1), RetryMaxDelay = TimeSpan.FromMinutes(1) });
        var store = new OutboxStore(first, options, clock);
        var old = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(old);
        await using var second = Database();
        Assert.NotEqual(snapshot, (await second.OutboxMessages.AsNoTracking().SingleAsync(CancellationToken.None)).RowVersion);
        Assert.Equal(0, await second.OutboxMessages.Where(item => item.Id == row.Id && item.RowVersion == snapshot)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Attempts, 999), CancellationToken.None));
        clock.Advance(options.Value.LeaseDuration);
        var replacementStore = new OutboxStore(second, options, clock);
        var replacement = await replacementStore.ClaimAsync(CancellationToken.None);
        Assert.NotNull(replacement);
        Assert.False(await store.CompleteAsync(old, null, CancellationToken.None));
        Assert.True(await replacementStore.CompleteAsync(replacement, null, CancellationToken.None));
        Assert.Equal(OutboxStage.Completed, (await second.OutboxMessages.AsNoTracking().SingleAsync(CancellationToken.None)).Stage);
    }

    private static async Task HumanAsync(HttpClient browser)
    {
        await SqlAuthenticationFixture.LoginAsync(browser, "dispatcher@tests.localhost", Password);
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        using var authorize = await browser.GetAsync(QueryHelpers.AddQueryString("connect/authorize", new Dictionary<string, string?>
        { ["client_id"] = "sqlite-client", ["redirect_uri"] = "https://client.tests.localhost/auth/callback", ["response_type"] = "code", ["scope"] = "openid events.api", ["code_challenge_method"] = "S256", ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))) }), CancellationToken.None);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        var code = QueryHelpers.ParseQuery(authorize.Headers.Location!.Query)["code"].ToString();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        { ["grant_type"] = "authorization_code", ["client_id"] = "sqlite-client", ["redirect_uri"] = "https://client.tests.localhost/auth/callback", ["code"] = code, ["code_verifier"] = verifier });
        using var redeemed = await browser.PostAsync("connect/token", form, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, redeemed.StatusCode);
        var token = await redeemed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        browser.DefaultRequestHeaders.Authorization = new("Bearer", token.GetProperty("access_token").GetString());
    }

    public async Task DisposeAsync()
    {
        await factory.DisposeAsync();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(path + suffix);
    }
}
