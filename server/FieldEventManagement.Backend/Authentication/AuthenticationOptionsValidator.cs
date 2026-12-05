using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Authentication;

public sealed class AuthenticationOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthenticationOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthenticationOptions options)
    {
        var errors = new List<string>();
        ValidateIdentity(options, errors);
        ValidateLifetimes(options, errors);
        ValidateRequestLimits(options, errors);
        if (!environment.IsDevelopment() && (string.IsNullOrWhiteSpace(options.SigningCertificatePath) || string.IsNullOrWhiteSpace(options.EncryptionCertificatePath)))
            errors.Add("Authentication signing and encryption certificate paths are required outside Development.");
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidateIdentity(AuthenticationOptions options, List<string> errors)
    {
        if (!IsHttpsOrigin(options.Issuer))
            errors.Add("Authentication:Issuer requires an exact HTTPS origin with trailing slash.");
        if (string.IsNullOrWhiteSpace(options.Audience)) errors.Add("Authentication:Audience is required.");
        if (string.IsNullOrWhiteSpace(options.SpaClientId)) errors.Add("Authentication:SpaClientId is required.");
        if (!IsHttpsOrigin(options.SpaOrigin))
            errors.Add("Authentication:SpaOrigin requires an exact HTTPS origin.");
    }

    private static void ValidateLifetimes(AuthenticationOptions options, List<string> errors)
    {
        if (options.AccessTokenLifetime <= TimeSpan.Zero) errors.Add("Authentication:AccessTokenLifetime must be positive.");
        if (options.SessionLifetime <= options.AccessTokenLifetime || options.SessionLifetime > DateTimeOffset.MaxValue - DateTimeOffset.UtcNow)
            errors.Add("Authentication:SessionLifetime must exceed Authentication:AccessTokenLifetime and fit the supported date range.");
        ValidateCodeLifetime(options, errors);
    }

    private static void ValidateCodeLifetime(AuthenticationOptions options, List<string> errors)
    {
        if (options.AuthorizationCodeLifetime <= TimeSpan.Zero || options.AuthorizationCodeLifetime > options.AccessTokenLifetime)
            errors.Add("Authentication:AuthorizationCodeLifetime must be positive and cannot exceed Authentication:AccessTokenLifetime.");
    }

    private static void ValidateRequestLimits(AuthenticationOptions options, List<string> errors)
    {
        ValidateLoginLimits(options, errors);
        ValidateTokenLimits(options, errors);
    }

    private static void ValidateLoginLimits(AuthenticationOptions options, List<string> errors)
    {
        if (options.LoginPermitLimit <= 0 || options.LoginWindow <= TimeSpan.Zero || options.LoginWindow.TotalMilliseconds > uint.MaxValue - 1)
            errors.Add("Authentication:LoginPermitLimit and Authentication:LoginWindow must fit the supported positive range.");
    }

    private static void ValidateTokenLimits(AuthenticationOptions options, List<string> errors)
    {
        if (options.TokenExchangeQueueLimit < 0) errors.Add("Authentication:TokenExchangeQueueLimit cannot be negative.");
        if (options.TokenExchangeTimeout <= TimeSpan.Zero || options.TokenExchangeTimeout.TotalMilliseconds > uint.MaxValue - 1)
            errors.Add("Authentication:TokenExchangeTimeout is outside the supported timer range.");
        if (options.MaxRequestBodyBytes <= 0) errors.Add("Authentication:MaxRequestBodyBytes must be positive.");
    }

    private static bool IsHttpsOrigin(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.AbsolutePath == "/"
        && HasNoExtras(uri);

    private static bool HasNoExtras(Uri uri) => uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
}
