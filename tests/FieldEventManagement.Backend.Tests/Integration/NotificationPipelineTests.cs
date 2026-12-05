using System.Security.Claims;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Events;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class NotificationPipelineTests : IAsyncLifetime
{
    private readonly NotificationFixture fixture = new();
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [Theory]
    [InlineData("endpoint")]
    [InlineData("device-empty")]
    [InlineData("device-long")]
    [InlineData("public-key")]
    [InlineData("auth-secret")]
    [InlineData("disabled")]
    public async Task InvalidOrDisabledEnrollmentCannotCreateSubscriptionsOrBindings(string fault)
    {
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        await using var scope = fixture.Services.CreateAsyncScope();
        var session = await scope.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(principal, CancellationToken.None);
        Assert.NotNull(session);
        var input = PushTestData.Enrollment(Guid.NewGuid().ToString("N"));
        input = fault switch
        {
            "endpoint" => input with { Endpoint = " " },
            "device-empty" => input with { DeviceId = " " },
            "device-long" => input with { DeviceId = new string('x', StorageLimits.DeviceId + 1) },
            "public-key" => input with { P256dh = " " },
            "auth-secret" => input with { Auth = " " },
            _ => input
        };
        if (fault == "disabled") fixture.Push.Enabled = false;
        var result = await scope.ServiceProvider.GetRequiredService<PushSubscriptions>().EnrollAsync(session, input, CancellationToken.None);
        Assert.Equal(fault == "disabled" ? EnrollmentOutcome.Disabled : EnrollmentOutcome.Invalid, result.Outcome);
        Assert.Null(result.Subscription);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.PushSubscriptions.AnyAsync(CancellationToken.None));
        Assert.False(await database.PushSessionBindings.AnyAsync(CancellationToken.None));
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(principal, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IncompletePrincipalsCannotResolveOrRevokeARealSession(bool missingSubject)
    {
        var original = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var subscription = await fixture.SubscriptionAsync(original, Guid.NewGuid().ToString("N"));
        var incomplete = new ClaimsPrincipal(original.Identities.Select(identity => identity.Clone()));
        if (missingSubject) incomplete.SetClaim(OpenIddictConstants.Claims.Subject, (string?)null);
        else incomplete.SetAuthorizationId(null);
        await using var scope = fixture.Services.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<HumanSessions>();
        Assert.Null(await sessions.FindEligibleAsync(incomplete, CancellationToken.None));
        await sessions.RevokeAsync(incomplete, CancellationToken.None);
        Assert.NotNull(await sessions.FindEligibleAsync(original, CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        Assert.Null((await database.PushSessionBindings.SingleAsync(value => value.SubscriptionId == subscription.Id, CancellationToken.None)).RevokedAtUtc);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, (await database.Set<OpenIddictEntityFrameworkCoreAuthorization>()
            .SingleAsync(value => value.Id == original.GetAuthorizationId(), CancellationToken.None)).Status);
    }

    [Fact]
    public async Task HumanAuthorizationSupportsNonHttpResourcesAndStillRejectsExpiredSessions()
    {
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        principal.SetScopes(AuthPolicies.HumanScope);
        await using var scope = fixture.Services.CreateAsyncScope();
        var handler = new HumanSessionHandler(scope.ServiceProvider.GetRequiredService<HumanSessions>());
        var requirement = new HumanSessionRequirement();
        var eligible = new AuthorizationHandlerContext([requirement], principal, new object());
        await handler.HandleAsync(eligible);
        Assert.True(eligible.HasSucceeded);
        fixture.Clock.Advance(TimeSpan.FromDays(8));
        var expired = new AuthorizationHandlerContext([requirement], principal, new object());
        await handler.HandleAsync(expired);
        Assert.False(expired.HasSucceeded);
    }

    [Fact]
    public async Task RevocationCannotRevokeAnotherSubjectsAuthorizationOrPushBinding()
    {
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var subscription = await fixture.SubscriptionAsync(principal, Guid.NewGuid().ToString("N"));
        var forged = new ClaimsPrincipal(principal.Identities.Select(identity => identity.Clone()));
        forged.SetClaim(OpenIddictConstants.Claims.Subject, fixture.DispatcherId);
        Assert.Equal(fixture.TechnicianId, principal.GetClaim(OpenIddictConstants.Claims.Subject));
        await using var scope = fixture.Services.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<HumanSessions>();
        await sessions.RevokeAsync(forged, CancellationToken.None);
        await using var database = fixture.Database.CreateContext();
        var authorization = await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().AsNoTracking()
            .SingleAsync(value => value.Id == principal.GetAuthorizationId(), CancellationToken.None);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, authorization.Status);
        Assert.Null((await database.PushSessionBindings.AsNoTracking().SingleAsync(value => value.SubscriptionId == subscription.Id, CancellationToken.None)).RevokedAtUtc);
        Assert.NotNull(await sessions.FindEligibleAsync(principal, CancellationToken.None));
        await sessions.RevokeAsync(principal, CancellationToken.None);
        Assert.Null(await sessions.FindEligibleAsync(principal, CancellationToken.None));
        Assert.NotNull((await database.PushSessionBindings.AsNoTracking().SingleAsync(value => value.SubscriptionId == subscription.Id, CancellationToken.None)).RevokedAtUtc);
    }

    [Fact]
    public async Task SessionExpiringBetweenResolutionAndEnrollmentCannotCreateAPushBinding()
    {
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        await using var scope = fixture.Services.CreateAsyncScope();
        var session = await scope.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(principal, CancellationToken.None);
        Assert.NotNull(session);
        fixture.Clock.Advance(TimeSpan.FromDays(8));
        var result = await scope.ServiceProvider.GetRequiredService<PushSubscriptions>()
            .EnrollAsync(session, PushTestData.Enrollment(Guid.NewGuid().ToString("N")), CancellationToken.None);
        Assert.Equal(EnrollmentOutcome.Disabled, result.Outcome);
        Assert.Null(result.Subscription);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.PushSubscriptions.AnyAsync(CancellationToken.None));
        Assert.False(await database.PushSessionBindings.AnyAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AckBeforeSignalSendReturnsIsDurableAndCannotBeRegressedByBookkeeping()
    {
        var seed = await fixture.SeedAsync(fixture.DispatcherId);
        var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        fixture.Services.GetRequiredService<EventConnections>().Add("dispatcher", principal);
        await fixture.SubscriptionAsync(principal, "one");
        fixture.Hub.OnNotification = async message =>
        {
            await using var ack = fixture.Services.CreateAsyncScope();
            Assert.Equal(AcknowledgementResult.Accepted, await ack.ServiceProvider.GetRequiredService<NotificationAcknowledgements>()
                .AcknowledgeAsync(message.Id, fixture.DispatcherId, CancellationToken.None));
        };
        await using var scope = fixture.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<OutboxStore>(); var row = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(row);
        await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().SendAsync(row, CancellationToken.None);
        await store.RecordSignalAttemptAsync(row, "late-bookkeeping-error", CancellationToken.None);
        Assert.Single(fixture.Hub.Received);
        fixture.Clock.Advance(fixture.Outbox.AcknowledgementTimeout + TimeSpan.FromSeconds(1));
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        Assert.NotNull((await database.UserNotifications.SingleAsync(value => value.Id == seed.Notification, CancellationToken.None)).AcknowledgedAtUtc);
        Assert.Equal(OutboxStage.Completed, (await database.OutboxMessages.SingleAsync(value => value.Id == seed.Work, CancellationToken.None)).Stage);
        Assert.Empty(await database.NotificationDeliveries.ToListAsync(CancellationToken.None));
        Assert.Empty(fixture.Sender.Calls);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CrashAfterEligibilityAndAfterSendBothRecoverAtThePersistedDeadline(bool sent)
    {
        var seed = await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        await fixture.SubscriptionAsync(principal, "recovery");
        await using var scope = fixture.Services.CreateAsyncScope(); var store = scope.ServiceProvider.GetRequiredService<OutboxStore>();
        var row = await store.ClaimAsync(CancellationToken.None); Assert.NotNull(row);
        Assert.True(await store.PrepareAcknowledgementAsync(row, connected: true, CancellationToken.None));
        if (sent) await fixture.Hub.NotificationReceived(new(seed.Notification, null, NotificationKind.EventCreated, "Update", "Generic", fixture.Clock.GetUtcNow()));
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
        fixture.Clock.Advance(fixture.Outbox.AcknowledgementTimeout);
        var recovered = await store.ClaimAsync(CancellationToken.None); Assert.NotNull(recovered);
        await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().SendAsync(recovered, CancellationToken.None);
        await DeliverOneAsync();
        Assert.Single(fixture.Sender.Calls);
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(NotificationDeliveryStage.Sent, (await database.NotificationDeliveries.SingleAsync(CancellationToken.None)).Stage);
        Assert.Equal(OutboxStage.Completed, (await database.OutboxMessages.SingleAsync(value => value.Id == seed.Work, CancellationToken.None)).Stage);
    }
    [Fact]
    public async Task DisconnectedUserSchedulesImmediatelyAndNoSubscriptionStillRetainsInbox()
    {
        var seed = await fixture.SeedAsync(fixture.DispatcherId);
        await ProcessOutboxAsync(); await ProcessOutboxAsync();
        await using var database = fixture.Database.CreateContext();
        Assert.True(await database.UserNotifications.AnyAsync(value => value.Id == seed.Notification, CancellationToken.None));
        Assert.Equal(OutboxStage.Completed, (await database.OutboxMessages.SingleAsync(value => value.Id == seed.Work, CancellationToken.None)).Stage);
        Assert.Empty(await database.NotificationDeliveries.ToListAsync(CancellationToken.None));
    }
    [Fact]
    public async Task DeviceRetriesAreIndependentAndRetryAfterIsALowerBound()
    {
        await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var first = await fixture.SubscriptionAsync(principal, "rate-limited"); var second = await fixture.SubscriptionAsync(principal, "accepted");
        fixture.Sender.Handler = (subscription, _, _) => Task.FromResult(subscription.Id == first.Id
            ? new PushSendResult(PushOutcome.Retry, "provider-429", TimeSpan.FromHours(1)) : new PushSendResult(PushOutcome.Accepted));
        await ProcessOutboxAsync(); await ProcessOutboxAsync();
        var started = fixture.Clock.GetUtcNow();
        await DeliverOneAsync(); await DeliverOneAsync();
        var finished = fixture.Clock.GetUtcNow();
        await using var database = fixture.Database.CreateContext();
        var retry = await database.NotificationDeliveries.SingleAsync(value => value.SubscriptionId == first.Id, CancellationToken.None);
        Assert.Equal(NotificationDeliveryStage.Pending, retry.Stage); Assert.InRange(retry.NextAttemptAtUtc, started + TimeSpan.FromHours(1), finished + TimeSpan.FromHours(1));
        Assert.Equal(NotificationDeliveryStage.Sent, (await database.NotificationDeliveries.SingleAsync(value => value.SubscriptionId == second.Id, CancellationToken.None)).Stage);
    }
    [Fact]
    public async Task ExpiredEndpointIsDisabledWithoutAffectingOtherDevices()
    {
        await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var expired = await fixture.SubscriptionAsync(principal, "expired"); var active = await fixture.SubscriptionAsync(principal, "active");
        fixture.Sender.Handler = (subscription, _, _) => Task.FromResult(new PushSendResult(subscription.Id == expired.Id ? PushOutcome.Expired : PushOutcome.Accepted));
        await ProcessOutboxAsync(); await ProcessOutboxAsync(); await DeliverOneAsync(); await DeliverOneAsync();
        await using var database = fixture.Database.CreateContext();
        Assert.False((await database.PushSubscriptions.SingleAsync(value => value.Id == expired.Id, CancellationToken.None)).IsEnabled);
        Assert.True((await database.PushSubscriptions.SingleAsync(value => value.Id == active.Id, CancellationToken.None)).IsEnabled);
    }
    [Fact]
    public async Task LateAckAfterFanoutSuppressesPendingDeviceSendAndRemainsIdempotent()
    {
        var seed = await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        await fixture.SubscriptionAsync(principal, "late-ack"); await ProcessOutboxAsync(); await ProcessOutboxAsync();
        await using var scope = fixture.Services.CreateAsyncScope(); var ack = scope.ServiceProvider.GetRequiredService<NotificationAcknowledgements>();
        Assert.Equal(AcknowledgementResult.NotFound, await ack.AcknowledgeAsync(seed.Notification, fixture.TechnicianId, CancellationToken.None));
        Assert.Equal(AcknowledgementResult.Accepted, await ack.AcknowledgeAsync(seed.Notification, fixture.DispatcherId, CancellationToken.None));
        Assert.Equal(AcknowledgementResult.Accepted, await ack.AcknowledgeAsync(seed.Notification, fixture.DispatcherId, CancellationToken.None));
        await DeliverOneAsync(); Assert.Empty(fixture.Sender.Calls);
    }
    [Fact]
    public async Task LogoutPreservesAnotherSessionBindingAndLastRevocationBlocksDelivery()
    {
        var seed = await fixture.SeedAsync(fixture.DispatcherId); var first = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var second = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher"); var sub = await fixture.SubscriptionAsync(first, "shared-browser");
        await using var scope = fixture.Services.CreateAsyncScope(); var sessions = scope.ServiceProvider.GetRequiredService<HumanSessions>();
        var enrollment = PushTestData.Enrollment("shared-browser");
        var enrolled = await scope.ServiceProvider.GetRequiredService<PushSubscriptions>().EnrollAsync((await sessions.FindEligibleAsync(second, CancellationToken.None))!, enrollment, CancellationToken.None);
        Assert.Equal(EnrollmentOutcome.Enrolled, enrolled.Outcome);
        Assert.Equal(sub.Id, enrolled.Subscription!.Id);
        await using (var logout = fixture.Services.CreateAsyncScope())
            await logout.ServiceProvider.GetRequiredService<HumanSessions>().RevokeAsync(first, CancellationToken.None);
        Assert.True(await scope.ServiceProvider.GetRequiredService<PushSubscriptions>().EligibleAsync(sub.Id, fixture.DispatcherId, CancellationToken.None));
        await ProcessOutboxAsync(); await ProcessOutboxAsync();
        await using (var logout = fixture.Services.CreateAsyncScope())
            await logout.ServiceProvider.GetRequiredService<HumanSessions>().RevokeAsync(second, CancellationToken.None);
        await DeliverOneAsync(); Assert.Empty(fixture.Sender.Calls);
        await using var database = fixture.Database.CreateContext();
        Assert.All(await database.PushSessionBindings.ToArrayAsync(CancellationToken.None), value => Assert.NotNull(value.RevokedAtUtc));
        Assert.Null((await database.UserNotifications.SingleAsync(value => value.Id == seed.Notification, CancellationToken.None)).AcknowledgedAtUtc);
    }
    [Fact]
    public async Task ExpiredSessionCannotReceiveEvenWhenItsBindingIsNotRevoked()
    {
        await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        await fixture.SubscriptionAsync(principal, "expired-session"); await ProcessOutboxAsync(); await ProcessOutboxAsync();
        fixture.Clock.Advance(TimeSpan.FromDays(8)); await DeliverOneAsync(); Assert.Empty(fixture.Sender.Calls);
    }
    [Fact]
    public async Task MultipleTabsStayOnlineUntilLastEligibleConnectionLeaves()
    {
        await fixture.SeedAsync(fixture.TechnicianId); var first = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var second = await fixture.SessionAsync(fixture.TechnicianId, "Technician"); var connections = fixture.Services.GetRequiredService<EventConnections>();
        connections.Add("first", first); connections.Add("second", second);
        await using var scope = fixture.Services.CreateAsyncScope(); var presence = scope.ServiceProvider.GetRequiredService<PresencePublisher>();
        Assert.Contains(fixture.TechnicianId, await presence.OnlineUsersAsync(CancellationToken.None));
        connections.Remove("first"); Assert.Contains(fixture.TechnicianId, await presence.OnlineUsersAsync(CancellationToken.None));
        await scope.ServiceProvider.GetRequiredService<HumanSessions>().RevokeAsync(second, CancellationToken.None);
        Assert.Empty(await presence.OnlineUsersAsync(CancellationToken.None));
    }
    [Fact]
    public async Task ConnectedRecipientWithoutAckFallsBackAfterTheGracePeriod()
    {
        await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        fixture.Services.GetRequiredService<EventConnections>().Add("connected-no-ack", principal);
        await fixture.SubscriptionAsync(principal, "no-ack"); await ProcessOutboxAsync(); Assert.Single(fixture.Hub.Received);
        await using (var scope = fixture.Services.CreateAsyncScope())
            Assert.Null(await scope.ServiceProvider.GetRequiredService<OutboxStore>().ClaimAsync(CancellationToken.None));
        fixture.Clock.Advance(fixture.Outbox.AcknowledgementTimeout); await ProcessOutboxAsync(); await DeliverOneAsync();
        Assert.Single(fixture.Sender.Calls);
    }
    [Fact]
    public async Task AnExpiredDeviceLeaseCannotSendOrOverwriteItsReplacement()
    {
        await fixture.SeedAsync(fixture.DispatcherId); var principal = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        await fixture.SubscriptionAsync(principal, "fenced"); await ProcessOutboxAsync(); await ProcessOutboxAsync();
        await using var first = fixture.Services.CreateAsyncScope(); await using var second = fixture.Services.CreateAsyncScope();
        var oldStore = first.ServiceProvider.GetRequiredService<PushDeliveryStore>(); var newStore = second.ServiceProvider.GetRequiredService<PushDeliveryStore>();
        var old = await oldStore.ClaimAsync(CancellationToken.None); Assert.NotNull(old);
        fixture.Clock.Advance(fixture.Outbox.LeaseDuration); var replacement = await newStore.ClaimAsync(CancellationToken.None); Assert.NotNull(replacement);
        var stale = await first.ServiceProvider.GetRequiredService<PushDelivery>().SendAsync(old, CancellationToken.None);
        Assert.Equal(PushOutcome.Suppressed, stale.Outcome); Assert.Empty(fixture.Sender.Calls);
        Assert.False(await oldStore.CompleteAsync(old, stale, CancellationToken.None));
        var sent = await second.ServiceProvider.GetRequiredService<PushDelivery>().SendAsync(replacement, CancellationToken.None);
        Assert.True(await newStore.CompleteAsync(replacement, sent, CancellationToken.None)); Assert.Single(fixture.Sender.Calls);
    }

    private async Task ProcessOutboxAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope(); var store = scope.ServiceProvider.GetRequiredService<OutboxStore>();
        var row = await store.ClaimAsync(CancellationToken.None); Assert.NotNull(row);
        await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().SendAsync(row, CancellationToken.None);
        if (row.AcknowledgementEligibleAtUtc is null) await store.RecordSignalAttemptAsync(row, null, CancellationToken.None);
    }
    private async Task DeliverOneAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope(); var store = scope.ServiceProvider.GetRequiredService<PushDeliveryStore>();
        var row = await store.ClaimAsync(CancellationToken.None); Assert.NotNull(row);
        var result = await scope.ServiceProvider.GetRequiredService<PushDelivery>().SendAsync(row, CancellationToken.None);
        Assert.True(await store.CompleteAsync(row, result, CancellationToken.None));
    }
}
