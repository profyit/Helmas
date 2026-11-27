namespace FieldEventManagement.Agent.Configuration;

public enum DeliveryTransport { Grpc = 1, Rest = 2 }

public sealed class DeliveryOptions
{
    public const string SectionName = "Delivery";
    public string BackendUrl { get; set; } = "";
    public DeliveryTransport Transport { get; set; }
    public int MaxAttempts { get; set; }
    public TimeSpan RetryBaseDelay { get; set; }
    public TimeSpan RetryMaxDelay { get; set; }
    public TimeSpan ScanInterval { get; set; }
    public int MaxConcurrency { get; set; }
    public TimeSpan Timeout { get; set; }
    public TimeSpan LeaseDuration { get; set; }
    public long MaxOutstandingItems { get; set; }
    public long MaxOutstandingPayloadBytes { get; set; }
    public long MaxStorageBytes { get; set; }
    public long MinFreeDiskBytes { get; set; }
    public int MaxBodyBytes { get; set; }
    public TimeSpan DeliveredPayloadRetention { get; set; }
    public TimeSpan CleanupInterval { get; set; }

    public static bool IsValid(DeliveryOptions options) => new DeliveryOptionsValidator().Validate(null, options).Succeeded;
}
