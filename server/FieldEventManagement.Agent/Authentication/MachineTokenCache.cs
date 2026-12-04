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

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (token is not null && clock.GetUtcNow() < renewAtUtc) return token;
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
        catch (OpenIddict.Abstractions.OpenIddictExceptions.ProtocolException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        finally { gate.Release(); }
    }

    public async Task InvalidateAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try { token = null; renewAtUtc = default; }
        finally { gate.Release(); }
    }

    public void Dispose() => gate.Dispose();
}
