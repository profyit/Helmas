using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Operations;

public sealed class OperatorAuthenticationOptions : AuthenticationSchemeOptions
{
    public string Id { get; set; } = "";
    public string ApiKeySha256 { get; set; } = "";
}

public sealed class OperatorAuthentication(IOptionsMonitor<OperatorAuthenticationOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<OperatorAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "QueueOperator";
    public const string PolicyName = "QueueOperations";
    private const int MaximumKeyCharacters = 512;

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || Options.ApiKeySha256.Length == 0
            || !Request.Headers.TryGetValue("X-Operator-Key", out var keys) || keys.Count != 1
            || string.IsNullOrEmpty(keys[0]) || keys[0]!.Length > MaximumKeyCharacters)
            return Task.FromResult(AuthenticateResult.NoResult());
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(keys[0]!));
        if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(Options.ApiKeySha256)))
            return Task.FromResult(AuthenticateResult.Fail("Operator credentials are invalid."));
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Options.Id)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
