using System.Net;
using System.Net.Sockets;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Tests.Integration;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class PushConnectionBoundaryTests
{
    [Theory]
    [InlineData("unapproved.invalid", 443)]
    [InlineData("fcm.googleapis.com", 444)]
    public async Task UntrustedAuthorityIsRejectedBeforeDnsOrSocketAccess(string host, int port)
    {
        var resolver = new ControlledResolver([IPAddress.Parse("8.8.8.8")]);
        var policy = Policy(resolver);
        var error = await Assert.ThrowsAsync<HttpRequestException>(async () =>
        {
            await using var stream = await policy.ConnectAsync(new DnsEndPoint(host, port), CancellationToken.None);
        });
        Assert.Equal("Untrusted push authority.", error.Message);
        Assert.Equal(0, resolver.Calls);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("private-first")]
    [InlineData("private-last")]
    public async Task TheEntireDnsAnswerMustBePublicBeforeConnecting(string answer)
    {
        var publicAddress = IPAddress.Parse("8.8.8.8");
        var resolver = new ControlledResolver(answer switch
        {
            "private-first" => [IPAddress.Loopback, publicAddress],
            "private-last" => [publicAddress, IPAddress.Loopback],
            _ => []
        });
        var policy = Policy(resolver);
        Assert.False(await policy.ResolvesPubliclyAsync("https://fcm.googleapis.com/send", CancellationToken.None));
        var error = await Assert.ThrowsAsync<HttpRequestException>(async () =>
        {
            await using var stream = await policy.ConnectAsync(new DnsEndPoint("fcm.googleapis.com", 443), CancellationToken.None);
        });
        Assert.Equal("Nonpublic push address.", error.Message);
        Assert.Equal(2, resolver.Calls);
    }

    [Fact]
    public async Task DnsFailureRejectsEnrollmentAndCancellationIsNotConvertedToAnOrdinaryFailure()
    {
        var resolver = new ControlledResolver([]) { Failure = new SocketException((int)SocketError.HostNotFound) };
        var policy = Policy(resolver);
        Assert.False(await policy.ResolvesPubliclyAsync("https://fcm.googleapis.com/send", CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ResolvesPubliclyAsync("https://fcm.googleapis.com/send", cancellation.Token));
    }

    [Fact]
    public async Task CancelledPublicConnectionStopsBeforeNetworkIoAndPreservesCancellation()
    {
        var resolver = new ControlledResolver([IPAddress.Parse("8.8.8.8")]) { HonorCancellation = false };
        var policy = Policy(resolver);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await using var stream = await policy.ConnectAsync(new DnsEndPoint("fcm.googleapis.com", 443), cancellation.Token);
        });
        Assert.Equal(1, resolver.Calls);
    }

    private static PushEndpointPolicy Policy(ControlledResolver resolver) => new(Options.Create(PushTestData.Options()), resolver);
    private sealed class ControlledResolver(IPAddress[] addresses) : IPushAddressResolver
    {
        public int Calls { get; private set; }
        public Exception? Failure { get; init; }
        public bool HonorCancellation { get; init; } = true;
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            Assert.Equal("fcm.googleapis.com", host);
            Calls++;
            if (HonorCancellation) cancellationToken.ThrowIfCancellationRequested();
            return Failure is { } error ? Task.FromException<IPAddress[]>(error) : Task.FromResult(addresses);
        }
    }
}
