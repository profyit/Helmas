using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushOptions
{
    public const int SubscriptionLimit = 100;
    public int MaximumSubscriptionsPerUser { get; set; }
    public bool Enabled { get; set; }
    public string Subject { get; set; } = "";
    public string PublicKey { get; set; } = "";
    public string PrivateKey { get; set; } = "";
    public string[] AllowedProviderDomains { get; set; } = [];
    public TimeSpan SendTimeout { get; set; }
    public int TimeToLiveSeconds { get; set; }
}
public sealed class PushOptionsValidator : IValidateOptions<PushOptions>
{
    public ValidateOptionsResult Validate(string? name, PushOptions value)
    {
        if (!value.Enabled) return ValidateOptionsResult.Success;
        if (!ValidDeliverySettings(value))
            return ValidateOptionsResult.Fail("Push requires a mailto/HTTPS subject, trusted DNS provider domains, positive bounded timeout and TTL.");
        return ValidateVapidKeys(value);
    }

    private static bool ValidDeliverySettings(PushOptions value) => ValidSubject(value.Subject)
        && ValidDeliveryLimits(value) && ValidProviders(value.AllowedProviderDomains);

    private static bool ValidSubject(string value) => Uri.TryCreate(value, UriKind.Absolute, out var subject)
        && subject.Scheme is "mailto" or "https";

    private static bool ValidDeliveryLimits(PushOptions value) => value.SendTimeout > TimeSpan.Zero
        && value.SendTimeout.TotalMilliseconds < int.MaxValue && value.TimeToLiveSeconds > 0
        && value.MaximumSubscriptionsPerUser is >= 1 and <= PushOptions.SubscriptionLimit;

    private static bool ValidProviders(string[] domains) => domains.Length > 0
        && !domains.Any(domain => Uri.CheckHostName(domain) != UriHostNameType.Dns || domain.Contains('*'));

    private static ValidateOptionsResult ValidateVapidKeys(PushOptions value)
    {
        try
        {
            var publicKey = WebEncoders.Base64UrlDecode(value.PublicKey); var privateKey = WebEncoders.Base64UrlDecode(value.PrivateKey);
            if (publicKey.Length != PushEndpointPolicy.PublicKeyBytes || publicKey[0] != PushEndpointPolicy.UncompressedPoint || privateKey.Length != PushEndpointPolicy.PrivateKeyBytes)
                return ValidateOptionsResult.Fail("Push public/private keys must be a matching P-256 VAPID pair.");
            using var key = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = privateKey,
                Q = new ECPoint { X = publicKey[PushEndpointPolicy.PointPrefixBytes..(PushEndpointPolicy.PointPrefixBytes + PushEndpointPolicy.PrivateKeyBytes)], Y = publicKey[(PushEndpointPolicy.PointPrefixBytes + PushEndpointPolicy.PrivateKeyBytes)..] }
            });
            var data = new byte[] { 1 }; var signature = key.SignData(data, HashAlgorithmName.SHA256);
            using var verifier = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = publicKey[PushEndpointPolicy.PointPrefixBytes..(PushEndpointPolicy.PointPrefixBytes + PushEndpointPolicy.PrivateKeyBytes)], Y = publicKey[(PushEndpointPolicy.PointPrefixBytes + PushEndpointPolicy.PrivateKeyBytes)..] }
            });
            return verifier.VerifyData(data, signature, HashAlgorithmName.SHA256) ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Push VAPID keys do not match.");
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException or ArgumentException or PlatformNotSupportedException)
        { return ValidateOptionsResult.Fail("Push requires valid P-256 VAPID key material."); }
    }
}
