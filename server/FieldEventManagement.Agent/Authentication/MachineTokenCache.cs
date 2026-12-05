using Microsoft.Extensions.Options;
using OpenIddict.Client;

namespace FieldEventManagement.Agent.Authentication;

public sealed class MachineTokenCache(OpenIddictClientService client, IOptions<MachineAuthenticationOptions> options,
    TimeProvider clock) : IDisposable
{
    public const int MaximumAuthenticationAttempts = 2;
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? token;
    private DateTimeOffset renewAtUtc;

    /// <summary>Serializes token acquisition and renews before expiry using the configured skew.</summary>
    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (token is not null && clock.GetUtcNow() < renewAtUtc) return token;
            return await AcquireAsync(cancellationToken);
        }
        catch (OpenIddict.Abstractions.OpenIddictExceptions.ProtocolException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        finally { gate.Release(); }
    }

    private async Task<string> AcquireAsync(CancellationToken cancellationToken)
    {
        var result = await client.AuthenticateWithClientCredentialsAsync(new()
        {
            CancellationToken = cancellationToken,
            Scopes = ["events.ingest"]
        });
        if (string.IsNullOrWhiteSpace(result.AccessToken) || result.AccessTokenExpirationDate is not { } expires || expires <= clock.GetUtcNow())
            throw new InvalidOperationException("The identity server did not return a usable machine access token.");
        token = result.AccessToken;
        var remaining = expires - clock.GetUtcNow();
        var skew = options.Value.RenewalSkew < remaining / 2 ? options.Value.RenewalSkew : remaining / 2;
        renewAtUtc = expires - skew;
        return token;
    }

    /// <summary>Discards cached credentials so the transport can retry authentication with a fresh token.</summary>
    public async Task InvalidateAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try { token = null; renewAtUtc = default; }
        finally { gate.Release(); }
    }

    public void Dispose() => gate.Dispose();
}
