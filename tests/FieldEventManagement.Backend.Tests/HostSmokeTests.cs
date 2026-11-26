using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Backend.Tests;

public sealed class HostSmokeTests
{
    [Fact]
    public async Task LivenessDoesNotDependOnSqlAvailability()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/health/live", CancellationToken.None);
        response.EnsureSuccessStatusCode();
        Assert.Contains("FieldEventManagement.Backend", await response.Content.ReadAsStringAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OpenApiIncludesCarterLivenessEndpoint()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetStringAsync("/openapi/v1.json", CancellationToken.None);
        Assert.Contains("/health/live", response);
    }

    private static WebApplicationFactory<Program> CreateFactory() => new TestBackendFactory();

    private sealed class TestBackendFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development")
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Backend:SqlConnectionString"] = "Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
                    ["Backend:AllowedOrigins:0"] = "https://localhost:4200"
                }));
        }
    }
}
