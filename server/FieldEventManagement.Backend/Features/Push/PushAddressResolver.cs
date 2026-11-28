using System.Net;

namespace FieldEventManagement.Backend.Features.Push;

public interface IPushAddressResolver { Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken); }
public sealed class PushAddressResolver : IPushAddressResolver
{
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) => Dns.GetHostAddressesAsync(host, cancellationToken);
}
