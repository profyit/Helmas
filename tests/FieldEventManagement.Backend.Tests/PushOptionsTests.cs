using System.Security.Cryptography;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Tests.Integration;
using Microsoft.AspNetCore.WebUtilities;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class PushOptionsTests
{
    [Fact]
    public void IndividuallyValidButMismatchedVapidKeysCannotBeConfigured()
    {
        var options = PushTestData.Options();
        using var unrelated = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        options.PrivateKey = WebEncoders.Base64UrlEncode(unrelated.ExportParameters(true).D!);
        var result = new PushOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
        var error = Assert.Single(result.Failures);
        Assert.DoesNotContain(options.PrivateKey, error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("subject-relative")]
    [InlineData("subject-http")]
    [InlineData("timeout-zero")]
    [InlineData("timeout-overflow")]
    [InlineData("ttl")]
    [InlineData("subscriptions-zero")]
    [InlineData("subscriptions-overflow")]
    [InlineData("providers-empty")]
    [InlineData("providers-ip")]
    [InlineData("providers-wildcard")]
    [InlineData("invalid-base64")]
    [InlineData("public-length")]
    [InlineData("public-prefix")]
    [InlineData("private-length")]
    [InlineData("invalid-point")]
    public void InvalidPushConfigurationFailsWithoutRevealingKeyMaterial(string fault)
    {
        var options = PushTestData.Options();
        switch (fault)
        {
            case "subject-relative": options.Subject = "operator"; break;
            case "subject-http": options.Subject = "http://operator.example"; break;
            case "timeout-zero": options.SendTimeout = TimeSpan.Zero; break;
            case "timeout-overflow": options.SendTimeout = TimeSpan.FromMilliseconds(int.MaxValue); break;
            case "ttl": options.TimeToLiveSeconds = 0; break;
            case "subscriptions-zero": options.MaximumSubscriptionsPerUser = 0; break;
            case "subscriptions-overflow": options.MaximumSubscriptionsPerUser = PushOptions.SubscriptionLimit + 1; break;
            case "providers-empty": options.AllowedProviderDomains = []; break;
            case "providers-ip": options.AllowedProviderDomains = ["127.0.0.1"]; break;
            case "providers-wildcard": options.AllowedProviderDomains = ["*.example.com"]; break;
            case "invalid-base64": options.PrivateKey = "!not-base64!"; break;
            case "public-length": options.PublicKey = WebEncoders.Base64UrlEncode(new byte[4]); break;
            case "public-prefix": var key = WebEncoders.Base64UrlDecode(options.PublicKey); key[0] = 3; options.PublicKey = WebEncoders.Base64UrlEncode(key); break;
            case "private-length": options.PrivateKey = WebEncoders.Base64UrlEncode(new byte[2]); break;
            case "invalid-point": var point = new byte[65]; point[0] = 4; options.PublicKey = WebEncoders.Base64UrlEncode(point); break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        var result = new PushOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
        var error = Assert.Single(result.Failures);
        Assert.DoesNotContain(options.PrivateKey, error);
    }

    [Theory]
    [InlineData("mailto:operator@example.com", 1)]
    [InlineData("https://operator.example/contact", PushOptions.SubscriptionLimit)]
    public void BothContactSchemesAndSubscriptionBoundariesAreSupported(string subject, int subscriptions)
    {
        var options = PushTestData.Options(); options.Subject = subject;
        options.MaximumSubscriptionsPerUser = subscriptions;
        Assert.True(new PushOptionsValidator().Validate(null, options).Succeeded);
    }
}
