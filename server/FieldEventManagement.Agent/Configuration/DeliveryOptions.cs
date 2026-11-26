namespace FieldEventManagement.Agent.Configuration;

public enum DeliveryTransport { Grpc = 1, Rest = 2 }

public sealed class DeliveryOptions
{
    public const string SectionName = "Delivery";
    public string BackendUrl { get; set; } = "";
    public DeliveryTransport Transport { get; set; }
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

    public static bool IsValid(DeliveryOptions options) =>
        Uri.TryCreate(options.BackendUrl, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
        && Enum.IsDefined(options.Transport)
        && options.MaxConcurrency > 0 && options.Timeout > TimeSpan.Zero
        && options.LeaseDuration > options.Timeout && options.MaxOutstandingItems > 0
        && options.MaxBodyBytes > 0 && options.MaxOutstandingPayloadBytes >= options.MaxBodyBytes
        && options.MaxStorageBytes > options.MaxOutstandingPayloadBytes
        && options.MinFreeDiskBytes > 0 && options.DeliveredPayloadRetention > TimeSpan.Zero
        && options.CleanupInterval > TimeSpan.Zero;
}
