using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Authentication;

public sealed class AuthenticationOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthenticationOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthenticationOptions options)
    {
        var errors = new List<string>();
        if (!Uri.TryCreate(options.Issuer, UriKind.Absolute, out var issuer) || issuer.Scheme != Uri.UriSchemeHttps
            || issuer.AbsolutePath != "/" || issuer.UserInfo.Length != 0 || issuer.Query.Length != 0 || issuer.Fragment.Length != 0)
            errors.Add("Authentication:Issuer requires an exact HTTPS origin with trailing slash.");
        if (string.IsNullOrWhiteSpace(options.Audience)) errors.Add("Authentication:Audience is required.");
        if (string.IsNullOrWhiteSpace(options.SpaClientId)) errors.Add("Authentication:SpaClientId is required.");
        if (!Uri.TryCreate(options.SpaOrigin, UriKind.Absolute, out var spa) || spa.Scheme != Uri.UriSchemeHttps
            || spa.AbsolutePath != "/" || spa.UserInfo.Length != 0 || spa.Query.Length != 0 || spa.Fragment.Length != 0)
            errors.Add("Authentication:SpaOrigin requires an exact HTTPS origin.");
        if (options.AccessTokenLifetime <= TimeSpan.Zero) errors.Add("Authentication:AccessTokenLifetime must be positive.");
        if (options.SessionLifetime <= options.AccessTokenLifetime || options.SessionLifetime > DateTimeOffset.MaxValue - DateTimeOffset.UtcNow)
            errors.Add("Authentication:SessionLifetime must exceed Authentication:AccessTokenLifetime and fit the supported date range.");
        if (options.AuthorizationCodeLifetime <= TimeSpan.Zero || options.AuthorizationCodeLifetime > options.AccessTokenLifetime)
            errors.Add("Authentication:AuthorizationCodeLifetime must be positive and cannot exceed Authentication:AccessTokenLifetime.");
        if (options.LoginPermitLimit <= 0 || options.LoginWindow <= TimeSpan.Zero || options.LoginWindow.TotalMilliseconds > uint.MaxValue - 1)
            errors.Add("Authentication:LoginPermitLimit and Authentication:LoginWindow must fit the supported positive range.");
        if (options.TokenExchangeQueueLimit < 0) errors.Add("Authentication:TokenExchangeQueueLimit cannot be negative.");
        if (options.TokenExchangeTimeout <= TimeSpan.Zero || options.TokenExchangeTimeout.TotalMilliseconds > uint.MaxValue - 1)
            errors.Add("Authentication:TokenExchangeTimeout is outside the supported timer range.");
        if (options.MaxRequestBodyBytes <= 0) errors.Add("Authentication:MaxRequestBodyBytes must be positive.");
        if (!environment.IsDevelopment() && (string.IsNullOrWhiteSpace(options.SigningCertificatePath) || string.IsNullOrWhiteSpace(options.EncryptionCertificatePath)))
            errors.Add("Authentication signing and encryption certificate paths are required outside Development.");
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
