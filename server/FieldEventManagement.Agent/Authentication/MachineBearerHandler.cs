using System.Net.Http.Headers;
using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Authentication;

public sealed class MachineBearerHandler(MachineTokenCache tokens, IOptions<DeliveryOptions> delivery) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var origin = new Uri(delivery.Value.BackendUrl);
        if (request.RequestUri is not { } target || target.Scheme != Uri.UriSchemeHttps
            || target.GetLeftPart(UriPartial.Authority) != origin.GetLeftPart(UriPartial.Authority))
            throw new InvalidOperationException("Machine credentials can only be sent to the configured Backend HTTPS origin.");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }
}
