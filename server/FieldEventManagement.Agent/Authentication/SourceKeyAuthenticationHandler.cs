using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Authentication;

public sealed partial class SourceKeyAuthenticationHandler(IOptionsMonitor<SourceAuthenticationOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<SourceAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "SourceApiKey";
    public const string SourceClaim = "source_id";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var key = ApiKeyHeader.Read(Request, "X-Api-Key");
        if (key is null) return Task.FromResult(AuthenticateResult.NoResult());
        var fingerprint = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var match = FindCredential(fingerprint);
        if (match is null)
        {
            LogRejectedSourceKey(Logger);
            return Task.FromResult(AuthenticateResult.Fail("Source credentials are invalid."));
        }
        var identity = new ClaimsIdentity([new Claim(SourceClaim, match.SourceId)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Source API key rejected: no enabled credential matched the fingerprint.")]
    private static partial void LogRejectedSourceKey(ILogger logger);

    private SourceCredential? FindCredential(byte[] fingerprint)
    {
        SourceCredential? match = null;
        foreach (var source in Options.Sources)
        {
            var equal = CryptographicOperations.FixedTimeEquals(fingerprint, Convert.FromHexString(source.ApiKeySha256));
            if (equal && source.IsEnabled) match = source;
        }
        return match;
    }
}
