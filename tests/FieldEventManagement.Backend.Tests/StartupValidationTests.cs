using System.Diagnostics;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class StartupValidationTests
{
    private const string SecretMarker = "startup-secret-must-not-be-logged";

    [Theory]
    [InlineData("Backend:SqlConnectionString", "")]
    [InlineData("Backend:SqlConnectionString", "not a connection string")]
    [InlineData("Backend:SqlConnectionString", "Server=localhost;Database=master;Encrypt=true;TrustServerCertificate=false")]
    [InlineData("Backend:SqlConnectionString", "Server=localhost;Database=master;User ID=sa;Encrypt=true;TrustServerCertificate=false")]
    [InlineData("Backend:SqlConnectionString", "Server=localhost;Database=master;Integrated Security=true;Encrypt=false")]
    [InlineData("Backend:SqlConnectionString", "Server=localhost;Database=master;Integrated Security=true;Encrypt=true;TrustServerCertificate=true")]
    [InlineData("Backend:AllowedOrigins:0", "http://localhost:4200")]
    [InlineData("Backend:AllowedOrigins:0", "")]
    [InlineData("Backend:AllowedOrigins:0", "https://*.example.test")]
    [InlineData("Backend:AllowedOrigins:0", "https://localhost:4200/path")]
    public async Task InvalidConfigurationStopsTheActualProcessWithoutLoggingSecrets(string key, string value)
        => await AssertRejectedAsync(key, value, key);

    [Theory]
    [InlineData("Authentication:Issuer", "http://localhost:5001/", "Authentication:Issuer")]
    [InlineData("Authentication:SpaOrigin", "https://localhost:4200/path", "Authentication:SpaOrigin")]
    [InlineData("Authentication:AccessTokenLifetime", "00:00:00", "Authentication:AccessTokenLifetime")]
    [InlineData("Authentication:TokenExchangeTimeout", "00:00:00", "Authentication:TokenExchangeTimeout")]
    [InlineData("Outbox:AcknowledgementTimeout", "00:00:00", "Outbox:AcknowledgementTimeout")]
    [InlineData("Outbox:LeaseDuration", "00:00:05", "Outbox:LeaseDuration")]
    [InlineData("Outbox:MaxAttempts", "0", "Outbox:MaxAttempts")]
    [InlineData("Presence:RefreshInterval", "00:00:00", "Presence:RefreshInterval")]
    [InlineData("Push:Enabled", "true", "Push")]
    public async Task InvalidLaterFeatureConfigurationStopsBeforeDatabaseOrListenerStartup(string key, string value, string diagnostic)
        => await AssertRejectedAsync(key, value, diagnostic);

    private static async Task AssertRejectedAsync(string key, string value, string diagnostic)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("--urls=https://127.0.0.1:0");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["Backend__SqlConnectionString"] = $"Server=localhost;Database=master;User ID=sa;Password={SecretMarker};Encrypt=true;TrustServerCertificate=false";
        start.Environment["Backend__AllowedOrigins__0"] = "https://localhost:4200";
        start.Environment["Authentication__Issuer"] = "https://localhost:5001/";
        start.Environment["Authentication__SpaOrigin"] = "https://localhost:4200";
        start.Environment["Authentication__SpaClientId"] = "fixture-client";
        // Invalid options must reject before production keys or SQL are opened.
        start.Environment["Authentication__SigningCertificatePath"] = "unused-in-rejected-startup.pfx";
        start.Environment["Authentication__EncryptionCertificatePath"] = "unused-in-rejected-startup.pfx";
        start.Environment["Push__PrivateKey"] = SecretMarker;
        start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Backend.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        var logs = await output + await error;
        Assert.NotEqual(0, process.ExitCode);
        Assert.Contains(diagnostic, logs);
        Assert.DoesNotContain(SecretMarker, logs);
        Assert.DoesNotContain("Now listening", logs);
    }
}
