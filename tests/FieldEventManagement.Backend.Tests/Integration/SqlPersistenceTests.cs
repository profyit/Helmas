using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class SqlPersistenceTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    private static readonly EventActor Dispatcher = new("dispatcher", ActorRole.Dispatcher, true);

    [Fact]
    public async Task DemoInitializationRefusesToRebindAnExistingSourceGrant()
    {
        await using var database = fixture.CreateContext();
        var grant = await database.AgentSourceGrants.SingleAsync(CancellationToken.None);
        var originalApplication = grant.ApplicationId;
        var otherApplication = await database.Set<OpenIddictEntityFrameworkCoreApplication>()
            .SingleAsync(value => value.ClientId == fixture.Demo.SpaClientId, CancellationToken.None);
        var otherApplicationId = otherApplication.Id;
        Assert.NotNull(otherApplicationId);
        grant.ApplicationId = otherApplicationId;
        await database.SaveChangesAsync(CancellationToken.None);
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.StartAsync(migrate: false));
            Assert.Contains("Existing records were preserved", error.Message, StringComparison.Ordinal);
            await using var verification = fixture.CreateContext();
            Assert.Equal(otherApplicationId, (await verification.AgentSourceGrants.SingleAsync(CancellationToken.None)).ApplicationId);
            Assert.Equal(3, await verification.Users.CountAsync(CancellationToken.None));
        }
        finally
        {
            grant.ApplicationId = originalApplication;
            await database.SaveChangesAsync(CancellationToken.None);
        }
        await fixture.StartAsync(migrate: false);
    }

    [Fact]
    public async Task DemoIdentityFailureDoesNotPersistTheInvalidUserOrDiscloseItsPassword()
    {
        var originalEmail = fixture.Demo.DispatcherEmail;
        var originalPassword = fixture.Demo.DispatcherPassword;
        var email = $"rejected-{Guid.NewGuid():N}@tests.localhost";
        const string invalidPassword = "testpasswordwithoutrequiredcharacterclasses";
        try
        {
            fixture.Demo.DispatcherEmail = email;
            fixture.Demo.DispatcherPassword = invalidPassword;
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.StartAsync(migrate: false));
            Assert.Contains("Demo identity initialization failed", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(invalidPassword, error.Message, StringComparison.Ordinal);
            await using var database = fixture.CreateContext();
            Assert.False(await database.Users.AnyAsync(value => value.Email == email, CancellationToken.None));
            Assert.True(await database.Users.AnyAsync(value => value.Email == originalEmail, CancellationToken.None));
        }
        finally
        {
            fixture.Demo.DispatcherEmail = originalEmail;
            fixture.Demo.DispatcherPassword = originalPassword;
        }
        await fixture.StartAsync(migrate: false);
    }

    [Fact]
    public async Task SynchronousSavePersistsDomainChangesButRejectsAuditMutation()
    {
        await using var context = fixture.CreateContext();
        var value = NewEvent(context);
        context.SaveChanges();
        var dispatcher = await context.Users.SingleAsync(user => user.Email == fixture.Demo.DispatcherEmail, CancellationToken.None);
        value.AddComment(new(new EventActor(dispatcher.Id, ActorRole.Dispatcher, true), TimeProvider.System), "Synchronous persistence regression");
        context.SaveChanges();
        var history = value.History.First();
        var originalActor = history.ActorId;
        context.Entry(history).Property(entry => entry.ActorId).CurrentValue = "tampered";
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        await using var verification = fixture.CreateContext();
        Assert.Equal(originalActor, (await verification.EventHistory.SingleAsync(entry => entry.Id == history.Id, CancellationToken.None)).ActorId);
        Assert.True(await verification.EventComments.AnyAsync(comment => comment.EventId == value.Id && comment.Text == "Synchronous persistence regression", CancellationToken.None));
    }

    [Fact]
    public async Task FreshMigrationAndRepeatedStartupPreserveAccountsClientsAndData()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByEmailAsync(fixture.Demo.DispatcherEmail))!;
        var passwordHash = user.PasswordHash;
        var clientManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = (await clientManager.FindByClientIdAsync(fixture.Demo.AgentClientId, CancellationToken.None))!;
        var secret = ((OpenIddictEntityFrameworkCoreApplication)client).ClientSecret;
        var id = NewEvent(context).Id;
        await context.SaveChangesAsync(CancellationToken.None);
        await fixture.StartAsync();
        await fixture.StartAsync(migrate: false);
        await using var verification = fixture.CreateContext();
        Assert.Empty(await verification.Database.GetPendingMigrationsAsync(CancellationToken.None));
        Assert.Equal(passwordHash, (await verification.Users.SingleAsync(row => row.Id == user.Id, CancellationToken.None)).PasswordHash);
        Assert.True(await verification.Events.AnyAsync(row => row.Id == id, CancellationToken.None));
        Assert.Equal(3, await verification.Users.CountAsync(CancellationToken.None));
        Assert.Equal(2, await verification.Roles.CountAsync(CancellationToken.None));
        Assert.Equal(1, await verification.AgentSourceGrants.CountAsync(CancellationToken.None));
        Assert.Equal(secret, (await verification.Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(
            row => row.ClientId == fixture.Demo.AgentClientId, CancellationToken.None)).ClientSecret);
        Assert.True(await clientManager.ValidateClientSecretAsync(client, fixture.Demo.AgentClientSecret, CancellationToken.None));
        Assert.True(await users.IsInRoleAsync(user, "Dispatcher"));
        Assert.True(await users.CheckPasswordAsync(user, fixture.Demo.DispatcherPassword));
    }

    [Fact]
    public async Task IdentifiersAreCaseSensitiveAndUniqueByMessageAndSourceExternalPair()
    {
        var external = "case-" + Guid.NewGuid().ToString("N");
        await using (var context = fixture.CreateContext())
        {
            context.EventSources.Add(new EventSource { Id = "Source", DisplayName = "Case-sensitive source" });
            NewEvent(context, "source", external); NewEvent(context, "Source", external); NewEvent(context, "source", external.ToUpperInvariant());
            await context.SaveChangesAsync(CancellationToken.None);
        }
        await using (var duplicate = fixture.CreateContext())
        {
            NewEvent(duplicate, "source", external);
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync(CancellationToken.None));
        }
        await using var sameMessage = fixture.CreateContext();
        var saved = await sameMessage.Events.AsNoTracking().FirstAsync(row => row.ExternalEventId == external, CancellationToken.None);
        var value = FieldEvent.Create(new EventOrigin(saved.MessageId, "source", Guid.NewGuid().ToString("N"), new string('a', 64), "agent"), Details(), TimeProvider.System);
        sameMessage.Events.Add(value);
        await Assert.ThrowsAsync<DbUpdateException>(() => sameMessage.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task RowVersionRejectsStaleUpdateAndRollsBackItsAudit()
    {
        Guid id;
        await using (var setup = fixture.CreateContext()) { id = NewEvent(setup).Id; await setup.SaveChangesAsync(CancellationToken.None); }
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        var a = await first.Events.SingleAsync(row => row.Id == id, CancellationToken.None);
        var b = await second.Events.SingleAsync(row => row.Id == id, CancellationToken.None);
        var originalVersion = a.RowVersion.ToArray();
        a.ChangePriority(new(Dispatcher, TimeProvider.System), EventPriority.High);
        b.ChangePriority(new(Dispatcher, TimeProvider.System), EventPriority.Critical);
        await first.SaveChangesAsync(CancellationToken.None);
        Assert.False(originalVersion.SequenceEqual(a.RowVersion));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(CancellationToken.None));
        await using var verification = fixture.CreateContext();
        Assert.Equal(EventPriority.High, (await verification.Events.SingleAsync(row => row.Id == id, CancellationToken.None)).Priority);
        Assert.Equal(2, await verification.EventHistory.CountAsync(row => row.EventId == id, CancellationToken.None));
    }

    [Fact]
    public async Task EventHistoryNotificationOutboxAndReceiptRollbackAtomically()
    {
        var operation = Guid.NewGuid();
        Guid id;
        await using (var context = fixture.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
            id = NewEvent(context).Id;
            var user = await context.Users.FirstAsync(CancellationToken.None);
            var notification = new UserNotification
            {
                UserId = user.Id,
                EventId = id,
                Kind = NotificationKind.EventCreated,
                OperationId = operation,
                Title = "Event",
                Message = "Created",
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            context.UserNotifications.Add(notification);
            context.OutboxMessages.Add(new OutboxMessage
            {
                WorkKind = OutboxWorkKind.NotificationDelivery,
                NotificationId = notification.Id,
                OperationId = operation,
                NextAttemptAtUtc = DateTimeOffset.UtcNow
            });
            context.CommandReceipts.Add(new CommandReceipt
            {
                ActorUserId = user.Id,
                OperationId = operation,
                CommandKind = EventCommandKind.Assign,
                TargetId = id,
                RequestHash = new string('a', 64),
                ResultId = id,
                ResultCode = CommandResultCode.Completed,
                CompletedAtUtc = DateTimeOffset.UtcNow
            });
            await context.SaveChangesAsync(CancellationToken.None);
            await transaction.RollbackAsync(CancellationToken.None);
        }
        await using var verification = fixture.CreateContext();
        Assert.False(await verification.Events.AnyAsync(row => row.Id == id, CancellationToken.None));
        Assert.False(await verification.EventHistory.AnyAsync(row => row.EventId == id, CancellationToken.None));
        Assert.False(await verification.UserNotifications.AnyAsync(row => row.OperationId == operation, CancellationToken.None));
        Assert.False(await verification.OutboxMessages.AnyAsync(row => row.OperationId == operation, CancellationToken.None));
        Assert.False(await verification.CommandReceipts.AnyAsync(row => row.OperationId == operation, CancellationToken.None));
    }

    [Fact]
    public async Task LookupTablesJoinForDisplayAndRejectUndefinedClassificationValues()
    {
        Guid id;
        await using (var setup = fixture.CreateContext()) { id = NewEvent(setup).Id; await setup.SaveChangesAsync(CancellationToken.None); }
        await using var context = fixture.CreateContext();
        // A stored numeric classification resolves to its display row by join.
        var display = await context.Database.SqlQuery<string>(
            $"SELECT TOP(1) [s].[DisplayName] FROM [Events] [e] JOIN [EventStatuses] [s] ON [s].[Id] = [e].[Status] WHERE [e].[Id] = {id}")
            .ToListAsync(CancellationToken.None);
        Assert.Equal("New", Assert.Single(display));
        // Values outside the seeded vocabulary are rejected by the foreign key, not stored.
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            context.Database.ExecuteSqlAsync($"UPDATE [Events] SET [Status] = 99 WHERE [Id] = {id}"));
    }

    [Fact]
    public async Task HistoryAndCommentsAreAppendOnly()
    {
        await using var context = fixture.CreateContext();
        var value = NewEvent(context);
        var user = await context.Users.FirstAsync(CancellationToken.None);
        value.AddComment(new EventMutation(new EventActor(user.Id, ActorRole.Dispatcher, true), TimeProvider.System), "immutable");
        await context.SaveChangesAsync(CancellationToken.None);
        context.EventHistory.Remove(value.History.First());
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(CancellationToken.None));
        context.ChangeTracker.Clear();
        var comment = await context.EventComments.SingleAsync(row => row.EventId == value.Id, CancellationToken.None);
        context.EventComments.Remove(comment);
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OwnershipForeignKeysRejectCrossUserBindingsAndDeliveries()
    {
        await using var context = fixture.CreateContext();
        var users = await context.Users.Take(2).ToListAsync(CancellationToken.None);
        var subscription = new PushSubscription
        {
            UserId = users[0].Id,
            DeviceId = "device",
            Endpoint = "https://push.tests.localhost/subscription",
            EndpointHash = Guid.NewGuid().ToString("N").PadRight(64, 'a'),
            P256dh = "key",
            Auth = "auth",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        context.PushSubscriptions.Add(subscription);
        var notification = new UserNotification
        {
            UserId = users[1].Id,
            Kind = NotificationKind.EventCreated,
            OperationId = Guid.NewGuid(),
            Title = "Event",
            Message = "Created",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        context.UserNotifications.Add(notification);
        await context.SaveChangesAsync(CancellationToken.None);
        context.PushSessionBindings.Add(new PushSessionBinding { SubscriptionId = subscription.Id, SessionId = "session", UserId = users[1].Id, CreatedAtUtc = DateTimeOffset.UtcNow });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
        context.ChangeTracker.Clear();
        context.NotificationDeliveries.Add(new NotificationDelivery
        {
            NotificationId = notification.Id,
            SubscriptionId = subscription.Id,
            UserId = users[1].Id,
            NextAttemptAtUtc = DateTimeOffset.UtcNow
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task PendingClaimsAndCommandReceiptsEnforceTheirUniqueKeys()
    {
        await using var context = fixture.CreateContext();
        var value = NewEvent(context);
        var technician = await context.Users.SingleAsync(row => row.Email == fixture.Demo.TechnicianEmail, CancellationToken.None);
        var request = new AssignmentRequest { EventId = value.Id, TechnicianId = technician.Id, RequestedAtUtc = DateTimeOffset.UtcNow };
        context.AssignmentRequests.Add(request);
        var operation = Guid.NewGuid();
        var receipt = new CommandReceipt
        {
            ActorUserId = technician.Id,
            OperationId = operation,
            CommandKind = EventCommandKind.CreateRequest,
            TargetId = value.Id,
            RequestHash = new string('a', 64),
            ResultId = request.Id,
            ResultCode = CommandResultCode.Completed,
            CompletedAtUtc = DateTimeOffset.UtcNow
        };
        context.CommandReceipts.Add(receipt);
        await context.SaveChangesAsync(CancellationToken.None);
        context.ChangeTracker.Clear();
        context.AssignmentRequests.Add(new AssignmentRequest { EventId = value.Id, TechnicianId = technician.Id, RequestedAtUtc = DateTimeOffset.UtcNow });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
        context.ChangeTracker.Clear();
        context.AssignmentRequests.Add(new AssignmentRequest
        {
            EventId = value.Id,
            TechnicianId = technician.Id,
            Status = AssignmentRequestStatus.Rejected,
            RequestedAtUtc = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync(CancellationToken.None);
        context.ChangeTracker.Clear();
        context.CommandReceipts.Add(receipt);
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task StartupRejectsMissingSchemaAndSystemDatabaseWithoutCreatingTables()
    {
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(fixture.ConnectionString);
        foreach (var catalog in new[] { "master", $"FieldEventsMissing_{Guid.NewGuid():N}" })
        {
            connection.InitialCatalog = catalog;
            await using var provider = new ServiceCollection().AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(connection.ConnectionString).UseOpenIddict()).BuildServiceProvider();
            var initializer = new BackendDatabaseInitializer(provider.GetRequiredService<IServiceScopeFactory>(),
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
                Microsoft.Extensions.Options.Options.Create(new FieldEventManagement.Backend.Infrastructure.BackendOptions()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.StartAsync(CancellationToken.None));
        }
    }

    [Fact]
    public async Task RepeatedSeedPreservesDisabledUsersAndRejectsSecretMismatch()
    {
        await using (var context = fixture.CreateContext())
        {
            var user = await context.Users.SingleAsync(row => row.Email == fixture.Demo.SecondTechnicianEmail, CancellationToken.None);
            user.IsEnabled = false;
            await context.SaveChangesAsync(CancellationToken.None);
        }
        await fixture.StartAsync();
        await using (var context = fixture.CreateContext())
            Assert.False((await context.Users.SingleAsync(row => row.Email == fixture.Demo.SecondTechnicianEmail, CancellationToken.None)).IsEnabled);
        var secret = fixture.Demo.AgentClientSecret;
        try
        {
            fixture.Demo.AgentClientSecret = Guid.NewGuid().ToString("N");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.StartAsync());
            Assert.Contains("Demo:AgentClientSecret", error.Message);
            Assert.DoesNotContain(fixture.Demo.AgentClientSecret, error.Message);
        }
        finally { fixture.Demo.AgentClientSecret = secret; }
        await fixture.StartAsync();
    }

    private static FieldEvent NewEvent(AppDbContext context, string source = "source", string? external = null)
    {
        var value = FieldEvent.Create(new EventOrigin(Guid.NewGuid(), source, external ?? Guid.NewGuid().ToString("N"), new string('a', 64), "agent"), Details(), TimeProvider.System);
        context.Events.Add(value);
        return value;
    }

    private static EventDetails Details() => new("type", "title", null, null, null, null, EventPriority.Normal,
        DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
}
