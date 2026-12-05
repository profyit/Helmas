using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class PushApiTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PushConfigurationExposesOnlyTheEnabledPublicKey(bool enabled)
    {
        await using var factory = enabled ? Factory() : fixture.NewInstance();
        using var client = Browser(factory);
        await AuthenticateAsync(client);
        var result = await client.GetFromJsonAsync<PushConfiguration>("/api/v1/push/configuration", CancellationToken.None);
        Assert.NotNull(result);
        Assert.Equal(enabled, result.Enabled);
        var expected = factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<PushOptions>>().Value;
        Assert.Equal(enabled ? expected.PublicKey : "", result.PublicKey);
    }
    [Fact]
    public async Task InvalidCurvePointReturnsBadRequestWithoutPersistingASubscriptionOrBinding()
    {
        await using var factory = Factory();
        using var client = Browser(factory);
        await AuthenticateAsync(client);
        var point = new byte[PushEndpointPolicy.PublicKeyBytes];
        point[0] = PushEndpointPolicy.UncompressedPoint;
        var input = PushTestData.Enrollment(Guid.NewGuid().ToString("N")) with { P256dh = WebEncoders.Base64UrlEncode(point) };
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscriptions = await database.PushSubscriptions.CountAsync(CancellationToken.None);
        var bindings = await database.PushSessionBindings.CountAsync(CancellationToken.None);
        using var response = await client.PostAsJsonAsync("/api/v1/push/subscriptions", input, CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(input.Auth, await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal(subscriptions, await database.PushSubscriptions.CountAsync(CancellationToken.None));
        Assert.Equal(bindings, await database.PushSessionBindings.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task EnrollmentProtectsKeysAndOwnershipIsNeverTransferredByDeviceId()
    {
        await using var factory = Factory(); using var first = Browser(factory); using var other = Browser(factory);
        await AuthenticateAsync(first); await AuthenticateAsync(other, technician: true);
        var input = PushTestData.Enrollment(Guid.NewGuid().ToString("N"));
        using var response = await first.PostAsJsonAsync("/api/v1/push/subscriptions", input, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var enrolled = await response.Content.ReadFromJsonAsync<PushSubscriptionView>(CancellationToken.None); Assert.NotNull(enrolled);
        Assert.DoesNotContain(input.Auth, await response.Content.ReadAsStringAsync(CancellationToken.None));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var row = await database.PushSubscriptions.SingleAsync(value => value.Id == enrolled.Id, CancellationToken.None);
            Assert.NotEqual(input.Endpoint, row.Endpoint); Assert.NotEqual(input.Auth, row.Auth);
            Assert.Equal(input.Auth, scope.ServiceProvider.GetRequiredService<PushSecrets>().Unprotect(row.Auth));
        }
        using var conflict = await other.PostAsJsonAsync("/api/v1/push/subscriptions", input with { DeviceId = "spoofed-device" }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var denied = await other.DeleteAsync($"/api/v1/push/subscriptions/{enrolled.Id}", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var own = await other.GetFromJsonAsync<PushSubscriptionView[]>("/api/v1/push/subscriptions", CancellationToken.None);
        Assert.DoesNotContain(own!, value => value.Id == enrolled.Id);
        using var removed = await first.DeleteAsync($"/api/v1/push/subscriptions/{enrolled.Id}", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        using var renewed = await first.PostAsJsonAsync("/api/v1/push/subscriptions", input, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var restored = await renewed.Content.ReadFromJsonAsync<PushSubscriptionView>(CancellationToken.None);
        Assert.Equal(enrolled.Id, restored!.Id);
        Assert.True(restored.BoundToCurrentSession);
        await using var verification = fixture.Database.CreateContext();
        Assert.True((await verification.PushSubscriptions.SingleAsync(value => value.Id == enrolled.Id, CancellationToken.None)).IsEnabled);
        var binding = Assert.Single(await verification.PushSessionBindings.Where(value => value.SubscriptionId == enrolled.Id).ToArrayAsync(CancellationToken.None));
        Assert.Null(binding.RevokedAtUtc);
    }
    [Fact]
    public async Task LocalLogoutRevokesOnlyItsSessionAndTellsBrowserToPreserveOtherBindings()
    {
        await using var factory = Factory(); using var first = Browser(factory); using var second = Browser(factory);
        await AuthenticateAsync(first); await AuthenticateAsync(second);
        var input = PushTestData.Enrollment(Guid.NewGuid().ToString("N"));
        using var one = await first.PostAsJsonAsync("/api/v1/push/subscriptions", input, CancellationToken.None);
        using var two = await second.PostAsJsonAsync("/api/v1/push/subscriptions", input, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, one.StatusCode); Assert.Equal(HttpStatusCode.OK, two.StatusCode);
        using var logout = await first.PostAsync("/api/v1/auth/logout", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal("false", logout.Headers.GetValues(PushSubscriptions.UnsubscribeAllowedHeader).Single());
        using var active = await second.GetAsync("/api/v1/auth/session", CancellationToken.None); Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        using var inactive = await first.GetAsync("/api/v1/auth/session", CancellationToken.None); Assert.Equal(HttpStatusCode.Unauthorized, inactive.StatusCode);
        using var final = await second.PostAsync("/api/v1/auth/logout", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, final.StatusCode);
        Assert.Equal("true", final.Headers.GetValues(PushSubscriptions.UnsubscribeAllowedHeader).Single());
        var enrolled = (await one.Content.ReadFromJsonAsync<PushSubscriptionView>(CancellationToken.None))!;
        await using var database = fixture.Database.CreateContext();
        Assert.False((await database.PushSubscriptions.SingleAsync(value => value.Id == enrolled.Id, CancellationToken.None)).IsEnabled);
        Assert.All(await database.PushSessionBindings.Where(value => value.SubscriptionId == enrolled.Id).ToArrayAsync(CancellationToken.None), value => Assert.NotNull(value.RevokedAtUtc));
    }
    [Fact]
    public async Task AckRequiresEligibilityAndOwnershipAndReadIsIndependent()
    {
        await using var factory = Factory(); using var owner = Browser(factory); using var other = Browser(factory);
        await AuthenticateAsync(owner); await AuthenticateAsync(other, technician: true);
        Guid id; Guid waitingId;
        await using (var database = fixture.Database.CreateContext())
        {
            var user = await database.Users.SingleAsync(value => value.Email == fixture.Database.Demo.DispatcherEmail, CancellationToken.None);
            var now = fixture.Clock.GetUtcNow();
            var notification = new UserNotification { UserId = user.Id, OperationId = Guid.NewGuid(), Kind = NotificationKind.EventCreated, Title = "Update", Message = "Safe", CreatedAtUtc = now };
            var waiting = new UserNotification { UserId = user.Id, OperationId = Guid.NewGuid(), Kind = NotificationKind.EventCreated, Title = "Waiting", Message = "Safe", CreatedAtUtc = now };
            database.UserNotifications.AddRange(notification, waiting); id = notification.Id; waitingId = waiting.Id;
            database.OutboxMessages.Add(new()
            {
                WorkKind = OutboxWorkKind.NotificationDelivery,
                NotificationId = id,
                OperationId = notification.OperationId,
                Stage = OutboxStage.AwaitingAcknowledgement,
                NextAttemptAtUtc = now + TimeSpan.FromHours(1),
                AcknowledgementEligibleAtUtc = now,
                AcknowledgementDeadlineUtc = now + TimeSpan.FromHours(1)
            });
            database.OutboxMessages.Add(new() { WorkKind = OutboxWorkKind.NotificationDelivery, NotificationId = waitingId, OperationId = waiting.OperationId, NextAttemptAtUtc = now + TimeSpan.FromHours(1) });
            await database.SaveChangesAsync(CancellationToken.None);
        }
        using var denied = await other.PostAsync($"/api/v1/notifications/{id}/ack", null, CancellationToken.None); Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var early = await owner.PostAsync($"/api/v1/notifications/{waitingId}/ack", null, CancellationToken.None); Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        using var read = await owner.PostAsync($"/api/v1/notifications/{id}/read", null, CancellationToken.None); Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        await using (var database = fixture.Database.CreateContext())
        {
            var row = await database.UserNotifications.SingleAsync(value => value.Id == id, CancellationToken.None);
            Assert.NotNull(row.ReadAtUtc); Assert.Null(row.AcknowledgedAtUtc);
        }
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var ack = await owner.PostAsync($"/api/v1/notifications/{id}/ack", null, CancellationToken.None); Assert.Equal(HttpStatusCode.NoContent, ack.StatusCode);
        }
    }
    private WebApplicationFactory<Program> Factory()
    {
        var push = PushTestData.Options();
        return fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Push:Enabled"] = "true",
                ["Push:Subject"] = push.Subject,
                ["Push:PublicKey"] = push.PublicKey,
                ["Push:PrivateKey"] = push.PrivateKey
            }));
            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<IPushAddressResolver, PublicTestResolver>());
                services.Replace(ServiceDescriptor.Singleton<IPushSender, RecordingPushSender>());
            });
        });
    }
    private static HttpClient Browser(WebApplicationFactory<Program> factory) => factory.CreateClient(new WebApplicationFactoryClientOptions
    { BaseAddress = new Uri(SqlAuthenticationFixture.Issuer), AllowAutoRedirect = false });
    private async Task AuthenticateAsync(HttpClient client, bool technician = false)
    {
        var tokens = await fixture.HumanTokensAsync(client, technician);
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("access_token").GetString());
    }
}
