using System.Net;
using FieldEventManagement.Backend.Features.Push;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class PushRegistrationCoverageTests
{
    [Fact]
    public async Task RegisteredNativeSenderSuppressesDisabledPushBeforeUnprotectingKeysOrConnecting()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Push:Enabled"] = "false" }).Build());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddPushFlow();
        await using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<IPushSender>();
        var result = await sender.SendAsync(new FieldEventManagement.Backend.Persistence.Entities.PushSubscription
        {
            UserId = "recipient",
            DeviceId = "device",
            EndpointHash = "hash",
            Endpoint = "invalid-protected-value",
            P256dh = "invalid-protected-value",
            Auth = "invalid-protected-value"
        }, new PushNotification(Guid.NewGuid(), null), CancellationToken.None);
        Assert.Equal(PushOutcome.Suppressed, result.Outcome);
        Assert.Equal("push-disabled", result.ErrorCode);
    }

    [Fact]
    public async Task NativeAddressResolverResolvesLocalhostAndHonorsCancellation()
    {
        var resolver = new PushAddressResolver();
        var addresses = await resolver.ResolveAsync("localhost", CancellationToken.None);
        Assert.NotEmpty(addresses);
        Assert.All(addresses, address => Assert.True(IPAddress.IsLoopback(address)));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => resolver.ResolveAsync("localhost", cancellation.Token));
    }
}
