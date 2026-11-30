using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Outbox;

public static class OutboxRegistration
{
    public static IServiceCollection AddOutboxFlow(this IServiceCollection services)
    {
        services.AddScoped<OutboxStore>();
        services.AddScoped<OutboxDispatcher>();
        services.AddOptions<OutboxOptions>().BindConfiguration("Outbox")
            .Validate(value => value.AcknowledgementTimeout > TimeSpan.Zero && value.AcknowledgementTimeout.TotalMilliseconds < int.MaxValue,
                "Outbox:AcknowledgementTimeout must be positive and fit the timer range.")
            .Validate(value => value.ScanInterval > TimeSpan.Zero && value.ScanInterval.TotalMilliseconds < uint.MaxValue,
                "Outbox:ScanInterval must fit the positive timer range.")
            .Validate(value => value.SendTimeout > TimeSpan.Zero && value.LeaseDuration > value.SendTimeout
                && value.LeaseDuration.TotalMilliseconds < int.MaxValue,
                "Outbox:LeaseDuration must exceed positive Outbox:SendTimeout and fit the timer range.")
            .Validate<IOptions<PushOptions>>((value, push) => !push.Value.Enabled || value.LeaseDuration > push.Value.SendTimeout,
                "Outbox:LeaseDuration must exceed Push:SendTimeout.")
            .Validate(value => value.MaxAttempts > 0 && value.RetryBaseDelay > TimeSpan.Zero
                && value.RetryMaxDelay >= value.RetryBaseDelay && value.RetryMaxDelay.TotalMilliseconds < uint.MaxValue,
                "Outbox:MaxAttempts and ordered Outbox:RetryBaseDelay/Outbox:RetryMaxDelay must be positive and bounded.").ValidateOnStart();
        services.AddHostedService<OutboxWorker>();
        return services;
    }
}
