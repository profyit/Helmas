using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class WorkflowMigrationTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    [Fact]
    public async Task NotificationScopeUpgradePreservesExistingReceiptsInboxAndAccounts()
    {
        // This fixture owns its unique database. Exercise the actual preceding schema,
        // including rows whose receipt identifiers must be backfilled during upgrade.
        await using var database = fixture.CreateContext();
        var user = await database.Users.SingleAsync(value => value.Email == fixture.Demo.DispatcherEmail, CancellationToken.None);
        var passwordHash = user.PasswordHash;
        var operationId = Guid.NewGuid(); var targetId = Guid.NewGuid(); var notificationId = Guid.NewGuid();
        var now = TimeProvider.System.GetUtcNow(); var hash = new string('a', 64);
        await database.GetService<IMigrator>().MigrateAsync("20261127110400_InitialDomain", CancellationToken.None);
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [CommandReceipts] ([ActorUserId], [OperationId], [CommandKind], [TargetId], [RequestHash], [ResultCode], [CompletedAtUtc])
            VALUES ({user.Id}, {operationId}, N'ChangePriority', {targetId}, {hash}, N'Completed', {now})
            """, CancellationToken.None);
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [UserNotifications] ([Id], [UserId], [OperationId], [Kind], [Title], [Message], [CreatedAtUtc])
            VALUES ({notificationId}, {user.Id}, {operationId}, {(int)NotificationKind.StatusChanged}, N'Legacy update', N'Keep this notification', {now})
            """, CancellationToken.None);
        await database.GetService<IMigrator>().MigrateAsync(cancellationToken: CancellationToken.None);
        database.ChangeTracker.Clear();
        var receipt = await database.CommandReceipts.SingleAsync(value => value.OperationId == operationId, CancellationToken.None);
        Assert.NotEqual(Guid.Empty, receipt.Id); Assert.Equal(targetId, receipt.TargetId); Assert.Equal(hash, receipt.RequestHash);
        // Legacy names are converted to their numeric enum values during the upgrade.
        Assert.Equal(EventCommandKind.ChangePriority, receipt.CommandKind);
        Assert.Equal(CommandResultCode.Completed, receipt.ResultCode);
        var notification = await database.UserNotifications.SingleAsync(value => value.Id == notificationId, CancellationToken.None);
        Assert.Null(notification.CommandReceiptId); Assert.Equal("Keep this notification", notification.Message);
        await fixture.StartAsync(); await fixture.StartAsync(migrate: false);
        Assert.Equal(passwordHash, (await database.Users.AsNoTracking().SingleAsync(value => value.Id == user.Id, CancellationToken.None)).PasswordHash);
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(CancellationToken.None));
    }
}
