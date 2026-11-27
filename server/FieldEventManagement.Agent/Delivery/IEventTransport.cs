using FieldEventManagement.Contracts;

namespace FieldEventManagement.Agent.Delivery;

public interface IEventTransport
{
    Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken);
}
