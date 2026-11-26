using System.Net;
using FieldEventManagement.TestSupport;

namespace FieldEventManagement.Agent.Tests.Integration;

[Trait("Category", "Bootstrap")]
public sealed class BootstrapEnvironmentTests
{
    [BootstrapTheory]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable)]
    public async Task AgentReportsLivenessSeparatelyFromDurableIngestionReadiness(string path, HttpStatusCode expected)
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        using var response = await client.GetAsync(new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_AGENT_URL"), path), CancellationToken.None);
        Assert.Equal(expected, response.StatusCode);
    }
}
