using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Configuration;

public sealed class DeliveryOptionsValidator : IValidateOptions<DeliveryOptions>
{
    private static readonly TimeSpan MaximumRequestTimeout = TimeSpan.FromMilliseconds(int.MaxValue);
    private static readonly TimeSpan MaximumTimerInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    public ValidateOptionsResult Validate(string? name, DeliveryOptions options)
    {
        var failures = new List<string>();
        ValidateBackend(options, failures);
        ValidateDispatch(options, failures);
        ValidateLease(options, failures);
        ValidateCapacity(options, failures);
        ValidateRetention(options, failures);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateBackend(DeliveryOptions options, List<string> failures)
    {
        if (!ValidBackendOrigin(options.BackendUrl))
            failures.Add("Delivery:BackendUrl must be an HTTPS origin without credentials, query or fragment.");
        if (!Enum.IsDefined(options.Transport)) failures.Add("Delivery:Transport must be Grpc or Rest.");
    }

    private static bool ValidBackendOrigin(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && HasNoExtras(uri) && uri.Scheme == Uri.UriSchemeHttps
        && uri.AbsolutePath == "/" && !uri.Host.Contains('*');

    private static bool HasNoExtras(Uri uri) => string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);

    private static void ValidateDispatch(DeliveryOptions options, List<string> failures)
    {
        if (options.MaxAttempts <= 0) failures.Add("Delivery:MaxAttempts must be positive.");
        ValidateRetrySchedule(options, failures);
        if (options.MaxConcurrency <= 0) failures.Add("Delivery:MaxConcurrency must be positive.");
    }

    private static void ValidateRetrySchedule(DeliveryOptions options, List<string> failures)
    {
        if (options.RetryBaseDelay <= TimeSpan.Zero || options.RetryMaxDelay < options.RetryBaseDelay
            || options.RetryMaxDelay > MaximumTimerInterval)
            failures.Add("Delivery:RetryBaseDelay and Delivery:RetryMaxDelay must be positive, ordered and fit the timer range.");
        ValidatePolling(options, failures);
    }

    private static void ValidatePolling(DeliveryOptions options, List<string> failures)
    {
        if (options.ScanInterval <= TimeSpan.Zero || options.ScanInterval > MaximumTimerInterval)
            failures.Add("Delivery:ScanInterval must fit the positive timer range.");
    }

    private static void ValidateLease(DeliveryOptions options, List<string> failures)
    {
        if (options.Timeout <= TimeSpan.Zero || options.Timeout > MaximumRequestTimeout)
            failures.Add("Delivery:Timeout must fit the positive HttpClient timeout range.");
        if (options.LeaseDuration <= options.Timeout || options.LeaseDuration > MaximumTimerInterval)
            failures.Add("Delivery:LeaseDuration must exceed Timeout and fit the timer range.");
    }

    private static void ValidateCapacity(DeliveryOptions options, List<string> failures)
    {
        ValidateQueueBudgets(options, failures);
        if (options.MaxStorageBytes <= options.MaxOutstandingPayloadBytes)
            failures.Add("Delivery:MaxStorageBytes must exceed MaxOutstandingPayloadBytes to leave storage headroom.");
        if (options.MinFreeDiskBytes <= 0) failures.Add("Delivery:MinFreeDiskBytes must be positive.");
    }

    private static void ValidateQueueBudgets(DeliveryOptions options, List<string> failures)
    {
        if (options.MaxOutstandingItems <= 0) failures.Add("Delivery:MaxOutstandingItems must be positive.");
        if (options.MaxBodyBytes <= 0) failures.Add("Delivery:MaxBodyBytes must be positive.");
        if (options.MaxOutstandingPayloadBytes <= 0 || options.MaxOutstandingPayloadBytes < options.MaxBodyBytes)
            failures.Add("Delivery:MaxOutstandingPayloadBytes must fit at least one MaxBodyBytes message.");
    }

    private static void ValidateRetention(DeliveryOptions options, List<string> failures)
    {
        if (options.DeliveredPayloadRetention <= TimeSpan.Zero)
            failures.Add("Delivery:DeliveredPayloadRetention must be positive.");
        if (options.CleanupInterval <= TimeSpan.Zero || options.CleanupInterval > MaximumTimerInterval)
            failures.Add("Delivery:CleanupInterval must fit the positive timer range.");
    }
}
