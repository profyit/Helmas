using System.Diagnostics;

namespace FieldEventManagement.Backend.Tests;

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
        start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Backend.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        var logs = await output + await error;
        Assert.NotEqual(0, process.ExitCode);
        Assert.Contains(key, logs);
        Assert.DoesNotContain(SecretMarker, logs);
        Assert.DoesNotContain("Now listening", logs);
    }
}
