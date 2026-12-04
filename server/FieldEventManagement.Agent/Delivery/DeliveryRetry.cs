using System.Security.Cryptography;
using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Delivery;

public sealed class DeliveryRetry(IOptions<DeliveryOptions> options)
{
    private const int MaximumExponent = 30;
    private const int JitterScale = 1000;
    private const int MinimumJitter = JitterScale / 2;

    /// <summary>Jitters capped exponential backoff; a longer server Retry-After takes precedence over that cap.</summary>
    public TimeSpan Delay(int attempt, TimeSpan? retryAfter)
    {
        var settings = options.Value;
        var ceiling = Math.Min(settings.RetryMaxDelay.TotalMilliseconds,
            settings.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(attempt - 1, MaximumExponent)));
        var jitter = RandomNumberGenerator.GetInt32(MinimumJitter, JitterScale + 1) / (double)JitterScale;
        var delay = TimeSpan.FromMilliseconds(ceiling * jitter);
        return retryAfter > delay ? retryAfter.Value : delay;
    }
}
