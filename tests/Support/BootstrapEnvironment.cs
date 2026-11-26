using System.Security.Cryptography.X509Certificates;

namespace FieldEventManagement.TestSupport;

[AttributeUsage(AttributeTargets.Method)]
public sealed class BootstrapFactAttribute : FactAttribute
{
    public BootstrapFactAttribute()
    {
        if (!BootstrapEnvironment.Enabled)
        {
            Skip = "Start Compose and set FIELD_EVENTS_BOOTSTRAP_TESTS=1 to run live environment checks.";
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class BootstrapTheoryAttribute : TheoryAttribute
{
    public BootstrapTheoryAttribute()
    {
        if (!BootstrapEnvironment.Enabled)
        {
            Skip = "Start Compose and set FIELD_EVENTS_BOOTSTRAP_TESTS=1 to run live environment checks.";
        }
    }
}

public static class BootstrapEnvironment
{
    public static bool Enabled => Environment.GetEnvironmentVariable("FIELD_EVENTS_BOOTSTRAP_TESTS") == "1";

    public static Uri Endpoint(string setting)
    {
        var value = Environment.GetEnvironmentVariable(setting);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"Set {setting} to the running service's HTTPS origin.");
        }
        return uri;
    }

    public static X509Certificate2 LoadAuthority()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FieldEventManagement.slnx")))
        {
            directory = directory.Parent;
        }
        if (directory is null)
        {
            throw new InvalidOperationException("Cannot locate the repository's development CA.");
        }
        return X509Certificate2.CreateFromPem(File.ReadAllText(Path.Combine(directory.FullName, "certs", "ca.crt")));
    }

    public static TimeSpan RequestTimeout { get; } = TimeSpan.FromSeconds(10);

    public static SocketsHttpHandler CreateHandler(X509Certificate2 authority, bool trustAuthority = true)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        if (trustAuthority)
        {
            policy.CustomTrustStore.Add(authority);
        }
        return new SocketsHttpHandler
        {
            UseProxy = false,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions { CertificateChainPolicy = policy }
        };
    }
}
