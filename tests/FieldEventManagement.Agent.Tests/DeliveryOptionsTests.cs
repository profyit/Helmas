using FieldEventManagement.Agent.Configuration;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class DeliveryOptionsTests
{
    [Fact]
    public void ValidConfigurationIsAccepted() => Assert.True(new DeliveryOptionsValidator().Validate(null, ValidOptions()).Succeeded);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveCapacityIsRejected(int capacity)
    {
        var options = ValidOptions();
        options.MaxOutstandingItems = capacity;
        Assert.False(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void LeaseMustOutlastTheNetworkDeadline()
    {
        var options = ValidOptions();
        options.LeaseDuration = options.Timeout;
        Assert.False(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://localhost:5001")]
    [InlineData("https://user:password@localhost:5001")]
    public void MissingOrUnsafeBackendAddressIsRejected(string address)
    {
        var options = ValidOptions();
        options.BackendUrl = address;
        Assert.False(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void AQueueMustFitAtLeastOnePermittedBody()
    {
        var options = ValidOptions();
        options.MaxOutstandingPayloadBytes = options.MaxBodyBytes - 1;
        Assert.False(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void AnUndefinedTransportIsRejected()
    {
        var options = ValidOptions();
        options.Transport = (DeliveryTransport)99;
        Assert.False(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }

    private static DeliveryOptions ValidOptions() => new()
    {
        BackendUrl = "https://localhost:5001",
        Transport = DeliveryTransport.Grpc,
        MaxConcurrency = 4,
        MaxAttempts = 20,
        RetryBaseDelay = TimeSpan.FromSeconds(1),
        RetryMaxDelay = TimeSpan.FromMinutes(1),
        ScanInterval = TimeSpan.FromSeconds(1),
        Timeout = TimeSpan.FromSeconds(5),
        LeaseDuration = TimeSpan.FromSeconds(30),
        MaxOutstandingItems = 10,
        MaxBodyBytes = 32768,
        MaxOutstandingPayloadBytes = 65536,
        MaxStorageBytes = 1048576,
        MinFreeDiskBytes = 1048576,
        DeliveredPayloadRetention = TimeSpan.FromDays(7),
        CleanupInterval = TimeSpan.FromMinutes(5)
    };

    [Theory]
    [InlineData("https://localhost:5001/path")]
    [InlineData("https://localhost:5001/?q=1")]
    [InlineData("https://localhost:5001/#part")]
    [InlineData("relative")]
    public void BackendAddressMustBeAnUnambiguousOrigin(string address)
    {
        var options = ValidOptions(); options.BackendUrl = address;
        var result = new DeliveryOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
        Assert.Contains("Delivery:BackendUrl", Assert.Single(result.Failures));
    }

    [Theory]
    [InlineData("attempts")]
    [InlineData("base-delay")]
    [InlineData("delay-order")]
    [InlineData("delay-overflow")]
    [InlineData("scan-zero")]
    [InlineData("scan-overflow")]
    [InlineData("concurrency")]
    [InlineData("timeout-zero")]
    [InlineData("timeout-overflow")]
    [InlineData("lease-overflow")]
    [InlineData("body-size")]
    [InlineData("payload-budget")]
    [InlineData("storage-headroom")]
    [InlineData("disk-headroom")]
    [InlineData("retention")]
    [InlineData("cleanup-zero")]
    [InlineData("cleanup-overflow")]
    public void EachOperationalBudgetRejectsItsUnsafeBoundary(string field)
    {
        var options = ValidOptions();
        var overflow = TimeSpan.FromMilliseconds(uint.MaxValue);
        switch (field)
        {
            case "attempts": options.MaxAttempts = 0; break;
            case "base-delay": options.RetryBaseDelay = TimeSpan.Zero; break;
            case "delay-order": options.RetryMaxDelay = options.RetryBaseDelay - TimeSpan.FromMilliseconds(1); break;
            case "delay-overflow": options.RetryMaxDelay = overflow; break;
            case "scan-zero": options.ScanInterval = TimeSpan.Zero; break;
            case "scan-overflow": options.ScanInterval = overflow; break;
            case "concurrency": options.MaxConcurrency = 0; break;
            case "timeout-zero": options.Timeout = TimeSpan.Zero; break;
            case "timeout-overflow": options.Timeout = TimeSpan.FromMilliseconds((long)int.MaxValue + 1); options.LeaseDuration = TimeSpan.FromMilliseconds(uint.MaxValue - 1); break;
            case "lease-overflow": options.LeaseDuration = overflow; break;
            case "body-size": options.MaxBodyBytes = 0; break;
            case "payload-budget": options.MaxOutstandingPayloadBytes = 0; break;
            case "storage-headroom": options.MaxStorageBytes = options.MaxOutstandingPayloadBytes; break;
            case "disk-headroom": options.MinFreeDiskBytes = 0; break;
            case "retention": options.DeliveredPayloadRetention = TimeSpan.Zero; break;
            case "cleanup-zero": options.CleanupInterval = TimeSpan.Zero; break;
            case "cleanup-overflow": options.CleanupInterval = overflow; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
        var result = new DeliveryOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
        Assert.Single(result.Failures);
    }

    [Theory]
    [InlineData(DeliveryTransport.Grpc)]
    [InlineData(DeliveryTransport.Rest)]
    public void LargestSupportedTimersAndExactByteCapacityRemainUsable(DeliveryTransport transport)
    {
        var options = ValidOptions(); options.Transport = transport;
        var maximum = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        options.Timeout = TimeSpan.FromMilliseconds(int.MaxValue);
        options.LeaseDuration = maximum; options.RetryMaxDelay = maximum;
        options.ScanInterval = maximum; options.CleanupInterval = maximum;
        options.MaxOutstandingPayloadBytes = options.MaxBodyBytes;
        options.MaxStorageBytes = options.MaxOutstandingPayloadBytes + 1;
        Assert.True(new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }
}
