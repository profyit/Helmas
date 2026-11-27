using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Authentication;

public sealed class SourceKeyAuthenticationHandler(IOptionsMonitor<SourceAuthenticationOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<SourceAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "SourceApiKey";
    public const string SourceClaim = "source_id";
    private const int MaximumKeyCharacters = 512;

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || !Request.Headers.TryGetValue("X-Api-Key", out var keys) || keys.Count != 1
            || string.IsNullOrEmpty(keys[0]) || keys[0]!.Length > MaximumKeyCharacters)
            return Task.FromResult(AuthenticateResult.NoResult());
        var fingerprint = SHA256.HashData(Encoding.UTF8.GetBytes(keys[0]!));
        SourceCredential? match = null;
        foreach (var source in Options.Sources)
        {
            var equal = CryptographicOperations.FixedTimeEquals(fingerprint, Convert.FromHexString(source.ApiKeySha256));
            if (equal && source.IsEnabled) match = source;
        }
        if (match is null) return Task.FromResult(AuthenticateResult.Fail("Source credentials are invalid."));
        var identity = new ClaimsIdentity([new Claim(SourceClaim, match.SourceId)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
