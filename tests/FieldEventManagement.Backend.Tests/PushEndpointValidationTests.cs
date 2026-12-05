using System.Net;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Tests.Integration;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class PushEndpointValidationTests
{
    [Theory]
    [InlineData("http://fcm.googleapis.com/send", false)]
    [InlineData("https://fcm.googleapis.com.evil.example/send", false)]
    [InlineData("https://fcm.googleapis.com@evil.example/send", false)]
    [InlineData("https://fcm.googleapis.com:444/send", false)]
    [InlineData("https://fcm.googleapis.com/send#fragment", false)]
    [InlineData("https://127.0.0.1/send", false)]
    [InlineData("https://localhost/send", false)]
    [InlineData("https://user@fcm.googleapis.com/send", false)]
    [InlineData("/send", false)]
    [InlineData("https://[::1]/send", false)]
    [InlineData("https://fcm.googleapis.com./send", false)]
    [InlineData("https://FCM.GOOGLEAPIS.COM/send", true)]
    [InlineData("https://device.fcm.googleapis.com/send", true)]
    [InlineData("https://fcm.googleapis.com:443/send", true)]
    [InlineData("https://fcm.googleapis.com/send?key=public", true)]
    [InlineData("https://fcm.googleapis.com", true)]
    public void EndpointAuthorityValidationUsesTheExactProviderBoundary(string endpoint, bool expected) =>
        Assert.Equal(expected, Policy().ValidUri(endpoint));

    [Fact]
    public void EndpointLengthLimitIncludesTheEntireUri()
    {
        const string prefix = "https://fcm.googleapis.com/";
        var boundary = prefix + new string('x', StorageLimits.PushEndpoint - prefix.Length);
        Assert.True(Policy().ValidUri(boundary));
        Assert.False(Policy().ValidUri(boundary + "x"));
    }

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("192.168.1.2", false)]
    [InlineData("198.18.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("2002:a00:1::", false)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2001:4860:4860::8888", true)]
    [InlineData("::ffff:8.8.8.8", true)]
    [InlineData("192.0.2.1", false)]
    [InlineData("224.0.0.1", false)]
    public void OnlyPublicAddressesMayBeConnected(string address, bool expected) =>
        Assert.Equal(expected, PushEndpointPolicy.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("valid", true)]
    [InlineData("public-base64", false)]
    [InlineData("public-length", false)]
    [InlineData("public-prefix", false)]
    [InlineData("public-point", false)]
    [InlineData("auth-base64", false)]
    [InlineData("auth-length", false)]
    [InlineData("public-too-long", false)]
    [InlineData("auth-too-long", false)]
    public void SubscriptionKeysRequireValidEncodingAndARealP256Point(string fault, bool expected)
    {
        var enrollment = PushTestData.Enrollment("unit-key-validation");
        var publicKey = enrollment.P256dh;
        var auth = enrollment.Auth;
        switch (fault)
        {
            case "public-base64": publicKey = "!invalid!"; break;
            case "public-length": publicKey = WebEncoders.Base64UrlEncode(new byte[4]); break;
            case "public-prefix": var bytes = WebEncoders.Base64UrlDecode(publicKey); bytes[0] = 3; publicKey = WebEncoders.Base64UrlEncode(bytes); break;
            case "public-point": var point = new byte[PushEndpointPolicy.PublicKeyBytes]; point[0] = PushEndpointPolicy.UncompressedPoint; publicKey = WebEncoders.Base64UrlEncode(point); break;
            case "auth-base64": auth = "!invalid!"; break;
            case "auth-length": auth = WebEncoders.Base64UrlEncode(new byte[15]); break;
            case "public-too-long": publicKey = new string('x', StorageLimits.PushKey + 1); break;
            case "auth-too-long": auth = new string('x', StorageLimits.PushKey + 1); break;
        }
        Assert.Equal(expected, PushEndpointPolicy.ValidKeys(publicKey, auth));
    }

    [Fact]
    public void VapidConfigurationValidatesMatchingKeysAndDoesNotRevealPrivateMaterial()
    {
        var value = PushTestData.Options(); var validator = new PushOptionsValidator();
        Assert.True(validator.Validate(null, value).Succeeded);
        var different = PushTestData.Options(); value.PrivateKey = different.PrivateKey;
        var result = validator.Validate(null, value); Assert.True(result.Failed);
        Assert.DoesNotContain(value.PrivateKey, string.Join(',', result.Failures!));
        value.Enabled = false; Assert.True(validator.Validate(null, value).Succeeded);
    }

    private static PushEndpointPolicy Policy() => new(Options.Create(new PushOptions { AllowedProviderDomains = ["fcm.googleapis.com"] }), new UnusedResolver());

    private sealed class UnusedResolver : IPushAddressResolver
    {
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Pure endpoint validation must not perform DNS lookups.");
    }
}
