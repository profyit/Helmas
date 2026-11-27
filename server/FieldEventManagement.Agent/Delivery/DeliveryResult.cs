namespace FieldEventManagement.Agent.Delivery;

public enum DeliveryDisposition { Delivered, Retry, DeadLetter }
public sealed record DeliveryResult(DeliveryDisposition Disposition, string? ErrorCode = null, TimeSpan? RetryAfter = null)
{
    public static DeliveryResult Success { get; } = new(DeliveryDisposition.Delivered);
}
