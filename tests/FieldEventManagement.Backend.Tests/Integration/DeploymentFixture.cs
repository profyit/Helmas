using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace FieldEventManagement.Backend.Tests.Integration;

public sealed class DeploymentFixture : IDisposable
{
    public Uri BackendUrl { get; } = Endpoint("FIELD_EVENTS_BACKEND_URL");
    public Uri AgentUrl { get; } = Endpoint("FIELD_EVENTS_AGENT_URL");
    public Uri ClientUrl { get; } = Endpoint("FIELD_EVENTS_CLIENT_URL");

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private readonly X509Certificate2 authority = X509Certificate2.CreateFromPem(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Certificates", "ca.crt")));
    private readonly SocketsHttpHandler trustedHandler = new() { UseProxy = false };
    private readonly SocketsHttpHandler untrustedHandler = new() { UseProxy = false };

    public DeploymentFixture()
    {
        var trustedPolicy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        trustedPolicy.CustomTrustStore.Add(authority);
        trustedHandler.SslOptions = new SslClientAuthenticationOptions { CertificateChainPolicy = trustedPolicy };
        untrustedHandler.SslOptions = new SslClientAuthenticationOptions
        {
            CertificateChainPolicy = new X509ChainPolicy
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                RevocationMode = X509RevocationMode.NoCheck
            }
        };
        Client = new HttpClient(trustedHandler, disposeHandler: false) { Timeout = RequestTimeout };
        UntrustedClient = new HttpClient(untrustedHandler, disposeHandler: false) { Timeout = RequestTimeout };
    }

    public HttpClient Client { get; }
    public HttpClient UntrustedClient { get; }

    private static Uri Endpoint(string setting)
    {
        if (!Uri.TryCreate(Environment.GetEnvironmentVariable(setting), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"Set {setting} to the HTTPS origin in .runsettings or the test environment.");
        }
        return uri;
    }

    public void Dispose()
    {
        Client.Dispose();
        UntrustedClient.Dispose();
        trustedHandler.Dispose();
        untrustedHandler.Dispose();
        authority.Dispose();
    }
}
