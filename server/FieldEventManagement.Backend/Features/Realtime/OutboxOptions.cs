namespace FieldEventManagement.Backend.Features.Realtime;

public sealed class OutboxOptions
{
    public TimeSpan ScanInterval { get; set; }
    public TimeSpan SendTimeout { get; set; }
    public TimeSpan LeaseDuration { get; set; }
    public TimeSpan RetryBaseDelay { get; set; }
    public TimeSpan RetryMaxDelay { get; set; }
    public int MaxAttempts { get; set; }
}
