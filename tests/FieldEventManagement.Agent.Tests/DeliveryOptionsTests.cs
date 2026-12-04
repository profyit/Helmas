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
}
