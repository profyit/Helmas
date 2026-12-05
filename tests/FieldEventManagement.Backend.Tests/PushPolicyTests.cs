using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class PushPolicyTests
{
    [Theory]
    [InlineData("http://fcm.googleapis.com/send")]
    [InlineData("https://fcm.googleapis.com.evil.example/send")]
    [InlineData("https://fcm.googleapis.com@evil.example/send")]
    [InlineData("https://fcm.googleapis.com:444/send")]
    [InlineData("https://fcm.googleapis.com/send#fragment")]
    [InlineData("https://127.0.0.1/send")]
    [InlineData("https://localhost/send")]
    public void UntrustedSubscriptionAuthoritiesAreRejected(string endpoint) => Assert.False(
        new PushEndpointPolicy(Options.Create(PushTestData.Options()), new PublicTestResolver()).ValidUri(endpoint));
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
    public void OnlyPublicAddressesMayBeConnected(string address, bool expected) => Assert.Equal(expected, PushEndpointPolicy.IsPublic(IPAddress.Parse(address)));
    [Fact]
    public async Task DnsIsRevalidatedAndPrivateRebindingIsRejectedAtTheConnectionBoundary()
    {
        var resolver = new ChangingResolver(); var policy = new PushEndpointPolicy(Options.Create(PushTestData.Options()), resolver);
        Assert.True(await policy.ResolvesPubliclyAsync("https://fcm.googleapis.com/send", CancellationToken.None));
        resolver.Address = IPAddress.Loopback;
        await Assert.ThrowsAsync<HttpRequestException>(async () =>
        {
            await using var stream = await policy.ConnectAsync(new DnsEndPoint("fcm.googleapis.com", 443), CancellationToken.None);
        });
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
    [Theory]
    [InlineData(HttpStatusCode.Created, PushOutcome.Accepted)]
    [InlineData(HttpStatusCode.NotFound, PushOutcome.Expired)]
    [InlineData(HttpStatusCode.Gone, PushOutcome.Expired)]
    [InlineData(HttpStatusCode.TooManyRequests, PushOutcome.Retry)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PushOutcome.Retry)]
    [InlineData(HttpStatusCode.Redirect, PushOutcome.Rejected)]
    [InlineData(HttpStatusCode.BadRequest, PushOutcome.Rejected)]
    public async Task NativeSenderEncryptsSignsAndClassifiesProviderResultsWithoutInlineRetries(HttpStatusCode status, PushOutcome expected)
    {
        var input = PushTestData.Enrollment("native-crypto"); var settings = PushTestData.Options();
        var secrets = new PushSecrets(new EphemeralDataProtectionProvider());
        var subscription = new FieldEventManagement.Backend.Persistence.Entities.PushSubscription
        {
            UserId = "recipient",
            DeviceId = "browser",
            EndpointHash = "hash",
            Endpoint = secrets.Protect(input.Endpoint),
            P256dh = secrets.Protect(input.P256dh),
            Auth = secrets.Protect(input.Auth)
        };
        using var handler = new ProviderResponse(status); using var http = new HttpClient(handler);
        var sender = new PushSender(http, secrets, new PushEndpointPolicy(Options.Create(settings), new PublicTestResolver()), Options.Create(settings), TimeProvider.System);
        var result = await sender.SendAsync(subscription, new PushNotification(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);
        Assert.Equal(expected, result.Outcome); Assert.Equal(1, handler.Calls); Assert.True(handler.Encrypted); Assert.True(handler.Vapid);
        if (status == HttpStatusCode.TooManyRequests) Assert.Equal(TimeSpan.FromHours(1), result.RetryAfter);
    }
    [Theory]
    [InlineData("delta", 23)]
    [InlineData("date", 37)]
    [InlineData("missing", null)]
    public async Task SenderPreservesProviderRetryHintUsingItsClock(string hint, int? expectedSeconds)
    {
        var input = PushTestData.Enrollment("retry-hint");
        var settings = PushTestData.Options();
        var clock = new FixedClock();
        var secrets = new PushSecrets(new EphemeralDataProtectionProvider());
        var subscription = new FieldEventManagement.Backend.Persistence.Entities.PushSubscription
        {
            UserId = "recipient",
            DeviceId = "browser",
            EndpointHash = "hash",
            Endpoint = secrets.Protect(input.Endpoint),
            P256dh = secrets.Protect(input.P256dh),
            Auth = secrets.Protect(input.Auth)
        };
        var after = hint switch
        {
            "delta" => new RetryConditionHeaderValue(TimeSpan.FromSeconds(23)),
            "date" => new RetryConditionHeaderValue(clock.GetUtcNow().AddSeconds(37)),
            _ => null
        };
        using var handler = new ProviderResponse(HttpStatusCode.ServiceUnavailable, after);
        using var http = new HttpClient(handler);
        var sender = new PushSender(http, secrets, new PushEndpointPolicy(Options.Create(settings), new PublicTestResolver()), Options.Create(settings), clock);
        var result = await sender.SendAsync(subscription, new PushNotification(Guid.NewGuid(), null), CancellationToken.None);
        Assert.Equal(PushOutcome.Retry, result.Outcome);
        Assert.Equal("provider-503", result.ErrorCode);
        Assert.Equal(expectedSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null, result.RetryAfter);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    }

    private sealed class ChangingResolver : IPushAddressResolver
    {
        public IPAddress Address { get; set; } = IPAddress.Parse("8.8.8.8");
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) => Task.FromResult(new[] { Address });
    }
    private sealed class ProviderResponse(HttpStatusCode status, RetryConditionHeaderValue? retryAfter = null) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool Encrypted { get; private set; }
        public bool Vapid { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++; Vapid = request.Headers.Authorization?.Scheme == "vapid";
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Encrypted = request.Content.Headers.ContentEncoding.Contains("aes128gcm") && !Encoding.UTF8.GetString(bytes).Contains("Field event update", StringComparison.Ordinal);
            var response = new HttpResponseMessage(status);
            response.Headers.RetryAfter = retryAfter;
            if (status == HttpStatusCode.TooManyRequests) response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(1));
            if (status == HttpStatusCode.Redirect) response.Headers.Location = new Uri("https://127.0.0.1/private");
            return response;
        }
    }
}
