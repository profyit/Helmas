using System.Diagnostics;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class StartupValidationTests
{
    [Theory]
    [InlineData("Delivery:BackendUrl", "")]
    [InlineData("Delivery:BackendUrl", "http://localhost:5001")]
    [InlineData("Delivery:BackendUrl", "https://source-secret@localhost:5001")]
    [InlineData("Delivery:Transport", "unsupported")]
    [InlineData("Delivery:MaxConcurrency", "0")]
    [InlineData("Delivery:MaxOutstandingItems", "-1")]
    [InlineData("Delivery:MaxOutstandingPayloadBytes", "1")]
    [InlineData("Delivery:MaxStorageBytes", "1")]
    [InlineData("Delivery:MinFreeDiskBytes", "0")]
    [InlineData("Delivery:MaxBodyBytes", "2147483648")]
    [InlineData("Delivery:Timeout", "-00:00:01")]
    [InlineData("Delivery:Timeout", "30.00:00:00")]
    [InlineData("Delivery:LeaseDuration", "00:00:05")]
    [InlineData("Delivery:CleanupInterval", "100.00:00:00")]
    [InlineData("Delivery:DeliveredPayloadRetention", "00:00:00")]
    [InlineData("Delivery:MaxAttempts", "0")]
    [InlineData("Delivery:RetryBaseDelay", "00:00:00")]
    [InlineData("Delivery:RetryMaxDelay", "00:00:00")]
    [InlineData("Delivery:ScanInterval", "00:00:00")]
    [InlineData("Mqtt:Enabled", "true")]
    [InlineData("Amqp:Enabled", "true")]
    [InlineData("OperatorAuthentication:ApiKeySha256", "not-a-digest")]
    public async Task InvalidConfigurationStopsTheActualProcessBeforeServing(string key, string value)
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
        start.Environment["Delivery__BackendUrl"] = "https://localhost:5001";
        start.Environment["MachineAuthentication__Issuer"] = "https://localhost:5001/";
        start.Environment["MachineAuthentication__ClientId"] = "fixture-client";
        start.Environment["MachineAuthentication__ClientSecret"] = "test-only-secret";
        start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Agent.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        var logs = await output + await error;
        Assert.NotEqual(0, process.ExitCode);
        Assert.Contains(key, logs);
        Assert.DoesNotContain("source-secret", logs);
        Assert.DoesNotContain("Now listening", logs);
    }
}
