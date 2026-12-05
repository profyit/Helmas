using System.Security.Cryptography;
using System.Text;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public sealed record PushEnrollment(string Endpoint, string P256dh, string Auth, string DeviceId);
public sealed record PushSubscriptionView(Guid Id, string DeviceId, string EndpointHash, bool BoundToCurrentSession);
public sealed record PushRevocation(bool UnsubscribeAllowed);
public enum EnrollmentOutcome { Enrolled, Invalid, Conflict, Disabled }
public sealed record EnrollmentResult(EnrollmentOutcome Outcome, PushSubscriptionView? Subscription = null);
public sealed class PushSubscriptions(AppDbContext database, HumanSessions sessions, PushSecrets secrets, PushEndpointPolicy policy,
    IOptions<PushOptions> options, TimeProvider clock)
{
    public const string UnsubscribeAllowedHeader = "X-Push-Unsubscribe-Allowed";
    /// <summary>Requires at least one unrevoked binding to a human session that remains eligible now.</summary>
    public async Task<bool> EligibleAsync(Guid subscriptionId, string userId, CancellationToken cancellationToken)
    {
        var bindings = await database.PushSessionBindings.AsNoTracking().Where(value => value.SubscriptionId == subscriptionId
            && value.UserId == userId && value.RevokedAtUtc == null).Select(value => value.SessionId).ToArrayAsync(cancellationToken);
        foreach (var session in bindings)
            if (await sessions.FindEligibleAsync(session, userId, cancellationToken) is not null) return true;
        return false;
    }
    /// <summary>Binds a validated, protected endpoint to an eligible session without transferring another account's endpoint.</summary>
    public async Task<EnrollmentResult> EnrollAsync(HumanSession session, PushEnrollment input, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return new(EnrollmentOutcome.Disabled);
        if (!ValidEnrollment(input)
            || !await policy.ResolvesPubliclyAsync(input.Endpoint, cancellationToken)) return new(EnrollmentOutcome.Invalid);
        var endpoint = new Uri(input.Endpoint).AbsoluteUri;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
        var id = Guid.CreateVersion7(clock.GetUtcNow());
        var protectedEndpoint = secrets.Protect(endpoint); var publicKey = secrets.Protect(input.P256dh); var auth = secrets.Protect(input.Auth);
        var now = clock.GetUtcNow();
        try
        {
            return await database.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                database.ChangeTracker.Clear();
                await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                // Enrollment races logout on the same authorization row. Serializable reads
                // ensure either this binding precedes revocation or the session is rejected.
                if (!await database.Set<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(value =>
                    value.Id == session.Id && value.Subject == session.User.Id && value.Status == OpenIddict.Abstractions.OpenIddictConstants.Statuses.Valid, cancellationToken)
                    || await sessions.FindEligibleAsync(session.Id, session.User.Id, cancellationToken) is null) return new EnrollmentResult(EnrollmentOutcome.Disabled);
                var row = await database.PushSubscriptions.SingleOrDefaultAsync(value => value.EndpointHash == hash, cancellationToken);
                if (await EnrollmentConflictAsync(session, row, cancellationToken)) return new EnrollmentResult(EnrollmentOutcome.Conflict);
                if (row is null)
                {
                    row = new()
                    {
                        Id = id,
                        UserId = session.User.Id,
                        DeviceId = input.DeviceId,
                        EndpointHash = hash,
                        Endpoint = protectedEndpoint,
                        P256dh = publicKey,
                        Auth = auth,
                        CreatedAtUtc = now,
                        UpdatedAtUtc = now
                    };
                    database.PushSubscriptions.Add(row);
                }
                else { row.Endpoint = protectedEndpoint; row.P256dh = publicKey; row.Auth = auth; row.IsEnabled = true; row.UpdatedAtUtc = now; }
                var binding = await database.PushSessionBindings.SingleOrDefaultAsync(value => value.SubscriptionId == row.Id && value.SessionId == session.Id, cancellationToken);
                if (binding is null) database.PushSessionBindings.Add(new() { SubscriptionId = row.Id, SessionId = session.Id, UserId = session.User.Id, CreatedAtUtc = now });
                else binding.RevokedAtUtc = null;
                await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
                return new EnrollmentResult(EnrollmentOutcome.Enrolled, new(row.Id, row.DeviceId, row.EndpointHash, true));
            });
        }
        catch (DbUpdateException exception) when (exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        { return new(EnrollmentOutcome.Conflict); }
    }

    private static bool ValidEnrollment(PushEnrollment input) => !string.IsNullOrWhiteSpace(input.Endpoint)
        && ValidDeviceId(input.DeviceId) && ValidKeyMaterial(input.P256dh, input.Auth);

    private static bool ValidDeviceId(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= StorageLimits.DeviceId;
    private static bool ValidKeyMaterial(string publicKey, string auth) => !string.IsNullOrWhiteSpace(publicKey)
        && !string.IsNullOrWhiteSpace(auth) && PushEndpointPolicy.ValidKeys(publicKey, auth);

    private async Task<bool> EnrollmentConflictAsync(HumanSession session, PushSubscription? row, CancellationToken cancellationToken)
    {
        if (row is not null && row.UserId != session.User.Id) return true;
        if (row is { IsEnabled: true }) return false;
        return await database.PushSubscriptions.CountAsync(value => value.UserId == session.User.Id && value.IsEnabled, cancellationToken)
            >= options.Value.MaximumSubscriptionsPerUser;
    }
    /// <summary>Revokes a selected subscription's user bindings, or this session's bindings when no ID is supplied.</summary>
    /// <remarks>Browser unsubscribe is allowed only when affected endpoints have no remaining eligible bindings.</remarks>
    public async Task<PushRevocation?> RevokeAsync(HumanSession session, Guid? subscriptionId, CancellationToken cancellationToken)
    {
        return await database.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            database.ChangeTracker.Clear();
            // Hold binding/range locks through the disable decision. Enrollment uses the
            // same isolation, so a new binding cannot commit between eligibility and disable.
            await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var query = database.PushSessionBindings.Where(value => value.UserId == session.User.Id);
            Guid[] affected;
            if (subscriptionId is { } target)
            {
                if (!await database.PushSubscriptions.AnyAsync(value => value.Id == target && value.UserId == session.User.Id, cancellationToken)) return null;
                query = query.Where(value => value.SubscriptionId == target); affected = [target];
            }
            else { query = query.Where(value => value.SessionId == session.Id); affected = await query.Select(value => value.SubscriptionId).ToArrayAsync(cancellationToken); }
            await query.Where(value => value.RevokedAtUtc == null).ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAtUtc, clock.GetUtcNow()), cancellationToken);
            var unsubscribeAllowed = await DisableUnboundAsync(session, affected, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new PushRevocation(unsubscribeAllowed);
        });
    }

    private async Task<bool> DisableUnboundAsync(HumanSession session, Guid[] affected, CancellationToken cancellationToken)
    {
        var unsubscribeAllowed = affected.Length > 0;
        foreach (var id in affected)
        {
            if (await EligibleAsync(id, session.User.Id, cancellationToken)) unsubscribeAllowed = false;
            else await database.PushSubscriptions.Where(value => value.Id == id && value.UserId == session.User.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.IsEnabled, false), cancellationToken);
        }
        return unsubscribeAllowed;
    }
}
