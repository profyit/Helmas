using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushDeliveryStore(AppDbContext database, IOptions<OutboxOptions> options, TimeProvider clock)
{
    private const int MaximumExponent = 30;
    public async Task<NotificationDelivery?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var row = await database.NotificationDeliveries.AsNoTracking().Where(value => value.Stage == NotificationDeliveryStage.Pending && value.NextAttemptAtUtc <= now
            || value.Stage == NotificationDeliveryStage.Processing && value.LeaseExpiresAtUtc <= now)
            .OrderBy(value => value.NextAttemptAtUtc).ThenBy(value => value.Id).FirstOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        var exhausted = row.Attempts >= options.Value.MaxAttempts;
        var owner = Guid.NewGuid().ToString("N"); var expiry = now + options.Value.LeaseDuration;
        var count = await database.NotificationDeliveries.Where(value => value.Id == row.Id && value.RowVersion == row.RowVersion)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, exhausted ? NotificationDeliveryStage.Failed : NotificationDeliveryStage.Processing)
                .SetProperty(value => value.Attempts, value => exhausted ? value.Attempts : value.Attempts + 1).SetProperty(value => value.LeaseOwner, exhausted ? null : owner)
                .SetProperty(value => value.LeaseExpiresAtUtc, exhausted ? (DateTimeOffset?)null : expiry).SetProperty(value => value.LastErrorCode, exhausted ? "attempts-exhausted" : null), cancellationToken);
        if (count == 0 || exhausted) return null;
        row.LeaseOwner = owner; row.LeaseExpiresAtUtc = expiry; row.Attempts++; return row;
    }
    public async Task<bool> CompleteAsync(NotificationDelivery row, PushSendResult result, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var stage = CompletionStage(result.Outcome, row.Attempts);
        var due = RetryDueAt(row.Attempts, result.RetryAfter, now);
        var updated = await database.NotificationDeliveries.Where(value => value.Id == row.Id && value.Stage == NotificationDeliveryStage.Processing
            && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, stage).SetProperty(value => value.LastErrorCode, result.ErrorCode)
                .SetProperty(value => value.NextAttemptAtUtc, due).SetProperty(value => value.LeaseOwner, (string?)null)
                .SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null)
                .SetProperty(value => value.ProviderAcceptedAtUtc, stage == NotificationDeliveryStage.Sent ? now : (DateTimeOffset?)null), cancellationToken);
        return updated != 0;
    }

    private NotificationDeliveryStage CompletionStage(PushOutcome outcome, int attempts) => outcome switch
    {
        PushOutcome.Accepted => NotificationDeliveryStage.Sent,
        PushOutcome.Expired or PushOutcome.Suppressed => NotificationDeliveryStage.Disabled,
        PushOutcome.Retry when attempts < options.Value.MaxAttempts => NotificationDeliveryStage.Pending,
        _ => NotificationDeliveryStage.Failed
    };

    private DateTimeOffset RetryDueAt(int attempts, TimeSpan? retryAfter, DateTimeOffset now)
    {
        var delay = TimeSpan.FromMilliseconds(Math.Min(options.Value.RetryMaxDelay.TotalMilliseconds,
            options.Value.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(attempts - 1, MaximumExponent))));
        if (retryAfter is { } after && after > delay) delay = after;
        return delay > DateTimeOffset.MaxValue - now ? DateTimeOffset.MaxValue : now + delay;
    }
}
