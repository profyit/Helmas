using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Realtime;

public enum AcknowledgementResult { Accepted, NotEligible, NotFound }
public sealed class NotificationAcknowledgements(AppDbContext database, TimeProvider clock)
{
    public async Task<AcknowledgementResult> AcknowledgeAsync(Guid id, string userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return await database.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var notification = await database.UserNotifications.AsNoTracking().SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId, cancellationToken);
            if (notification is null) return AcknowledgementResult.NotFound;
            if (notification.AcknowledgedAtUtc is not null) return AcknowledgementResult.Accepted;
            if (!await database.OutboxMessages.AnyAsync(value => value.NotificationId == id && value.AcknowledgementEligibleAtUtc != null, cancellationToken))
                return AcknowledgementResult.NotEligible;
            await database.UserNotifications.Where(value => value.Id == id && value.UserId == userId && value.AcknowledgedAtUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.AcknowledgedAtUtc, now), cancellationToken);
            await database.OutboxMessages.Where(value => value.NotificationId == id && value.AcknowledgementEligibleAtUtc != null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.Completed)
                    .SetProperty(value => value.ProcessedAtUtc, now).SetProperty(value => value.LeaseOwner, (string?)null)
                    .SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AcknowledgementResult.Accepted;
        });
    }
}
