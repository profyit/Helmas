using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Outbox;

public sealed class OutboxStore(AppDbContext database, IOptions<OutboxOptions> options, TimeProvider clock)
{
    public async Task<OutboxMessage?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var row = await database.OutboxMessages.AsNoTracking().Where(value =>
            value.Stage == OutboxStage.Pending && value.NextAttemptAtUtc <= now
            || value.Stage == OutboxStage.Processing && value.LeaseExpiresAtUtc <= now
            || (value.Stage == OutboxStage.AwaitingAcknowledgement || value.Stage == OutboxStage.PushPending) && value.NextAttemptAtUtc <= now)
            .OrderBy(value => value.NextAttemptAtUtc).ThenBy(value => value.Id).FirstOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        if (row.Attempts >= options.Value.MaxAttempts)
        {
            await database.OutboxMessages.Where(value => value.Id == row.Id && value.RowVersion == row.RowVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.DeadLetter)
                    .SetProperty(value => value.LeaseOwner, (string?)null).SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null)
                    .SetProperty(value => value.LastErrorCode, "attempts-exhausted"), cancellationToken);
            return null;
        }
        var owner = Guid.NewGuid().ToString("N");
        var expiry = now + options.Value.LeaseDuration;
        var updated = await database.OutboxMessages.Where(value => value.Id == row.Id && value.RowVersion == row.RowVersion)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.Processing)
                .SetProperty(value => value.Attempts, value => value.Attempts + 1)
                .SetProperty(value => value.LeaseOwner, owner).SetProperty(value => value.LeaseExpiresAtUtc, expiry), cancellationToken);
        if (updated == 0) return null;
        row.LeaseOwner = owner; row.LeaseExpiresAtUtc = expiry; row.Attempts++;
        return row;
    }

    public async Task<bool> PrepareAcknowledgementAsync(OutboxMessage row, bool connected, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var due = connected ? now + options.Value.AcknowledgementTimeout : now;
        var stage = connected ? OutboxStage.AwaitingAcknowledgement : OutboxStage.PushPending;
        var updated = await database.OutboxMessages.Where(value => value.Id == row.Id && value.Stage == OutboxStage.Processing
            && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, stage)
                .SetProperty(value => value.AcknowledgementEligibleAtUtc, now).SetProperty(value => value.AcknowledgementDeadlineUtc, due)
                .SetProperty(value => value.NextAttemptAtUtc, due), cancellationToken);
        return updated != 0;
    }

    public Task<bool> HasAcknowledgementEligibilityAsync(Guid id, CancellationToken cancellationToken) =>
        database.OutboxMessages.AnyAsync(value => value.Id == id && value.AcknowledgementEligibleAtUtc != null, cancellationToken);

    public async Task RecordSignalAttemptAsync(OutboxMessage row, string? errorCode, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await database.OutboxMessages.Where(value => value.Id == row.Id && value.Stage == OutboxStage.AwaitingAcknowledgement
            && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.LastErrorCode, errorCode)
                .SetProperty(value => value.LeaseOwner, (string?)null).SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null), cancellationToken);
    }

    public async Task<bool> CompleteAsync(OutboxMessage row, string? errorCode, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var stage = errorCode is null ? OutboxStage.Completed
            : row.Attempts >= options.Value.MaxAttempts ? OutboxStage.DeadLetter : OutboxStage.Pending;
        var delay = TimeSpan.FromMilliseconds(Math.Min(options.Value.RetryMaxDelay.TotalMilliseconds,
            options.Value.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(row.Attempts - 1, MaximumExponent))));
        var updated = await database.OutboxMessages.Where(value => value.Id == row.Id && value.Stage == OutboxStage.Processing
            && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, stage)
                .SetProperty(value => value.LeaseOwner, (string?)null).SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null)
                .SetProperty(value => value.LastErrorCode, errorCode).SetProperty(value => value.NextAttemptAtUtc, now + delay)
                .SetProperty(value => value.ProcessedAtUtc, stage == OutboxStage.Completed ? now : (DateTimeOffset?)null), cancellationToken);
        return updated != 0;
    }
    private const int MaximumExponent = 30;
}
