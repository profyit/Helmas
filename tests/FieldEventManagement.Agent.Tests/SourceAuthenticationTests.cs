using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class SourceAuthenticationTests
{
    [Fact]
    public async Task AuthenticatedIdentityIgnoresSpoofedPayloadSource()
    {
        await using var factory = new SourceFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Api-Key", factory.Key);
        using var response = await client.PostAsJsonAsync("/api/v1/source/auth", new { sourceId = "spoofed-source" }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.Equal("authenticated-source", body.GetProperty("sourceId").GetString());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong")]
    [InlineData("disabled")]
    [InlineData("multiple")]
    public async Task InvalidKeysCannotAuthenticate(string kind)
    {
        await using var factory = new SourceFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (kind != "missing") client.DefaultRequestHeaders.Add("X-Api-Key", kind == "disabled" ? factory.DisabledKey : "incorrect-key");
        if (kind == "multiple") client.DefaultRequestHeaders.Add("X-Api-Key", factory.Key);
        using var response = await client.PostAsJsonAsync("/api/v1/source/auth", new { }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SourceRateAndBodyLimitsAreEnforced()
    {
        await using var factory = new SourceFactory(permitLimit: 2);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Api-Key", factory.Key);
        using (var first = await client.PostAsJsonAsync("/api/v1/source/auth", new { }, CancellationToken.None))
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using (var content = new StringContent(new string('x', 32769)))
        using (var second = await client.PostAsync("/api/v1/source/auth", content, CancellationToken.None))
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, second.StatusCode);
        using var limited = await client.PostAsJsonAsync("/api/v1/source/auth", new { }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    private sealed class SourceFactory(int permitLimit = 60) : WebApplicationFactory<Program>
    {
        private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"field-events-source-{Guid.NewGuid():N}.db");
        public string Key { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        public string DisabledKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development").ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Delivery:BackendUrl"] = "https://backend.tests.localhost",
                    ["MachineAuthentication:Issuer"] = "https://backend.tests.localhost/",
                    ["MachineAuthentication:ClientId"] = "test-agent",
                    ["MachineAuthentication:ClientSecret"] = "test-only-secret",
                    ["AgentDatabase:Provider"] = "2",
                    ["ConnectionStrings:AgentDatabase"] = $"Data Source={databasePath};Pooling=False",
                    ["Database:ApplyMigrationsOnStartup"] = "true",
                    ["SourceAuthentication:Sources:0:SourceId"] = "authenticated-source",
                    ["SourceAuthentication:Sources:0:ApiKeySha256"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key))),
                    ["SourceAuthentication:Sources:1:SourceId"] = "disabled-source",
                    ["SourceAuthentication:Sources:1:ApiKeySha256"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DisabledKey))),
                    ["SourceAuthentication:Sources:1:IsEnabled"] = "false",
                    ["SourceAuthentication:PermitLimit"] = permitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }));
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(databasePath + suffix);
        }
    }
}
