using FieldEventManagement.Contracts;

namespace FieldEventManagement.Agent.Delivery;

public interface IEventTransport
{
    /// <summary>Delivers the stable envelope identity; success requires a matching persisted Backend receipt.</summary>
    Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken);
}
