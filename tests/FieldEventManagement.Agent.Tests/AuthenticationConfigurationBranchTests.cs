using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class AuthenticationConfigurationBranchTests
{
    [Theory]
    [InlineData("MachineAuthentication:Issuer", "relative")]
    [InlineData("MachineAuthentication:Issuer", "http://identity.tests.localhost/")]
    [InlineData("MachineAuthentication:Issuer", "https://identity.tests.localhost/path")]
    [InlineData("MachineAuthentication:Issuer", "https://user@identity.tests.localhost/")]
    [InlineData("MachineAuthentication:Issuer", "https://identity.tests.localhost/?query=value")]
    [InlineData("MachineAuthentication:Issuer", "https://identity.tests.localhost/#fragment")]
    [InlineData("MachineAuthentication:ClientId", " ")]
    [InlineData("MachineAuthentication:ClientSecret", " ")]
    public async Task MachineRegistrationRejectsEachAmbiguousIssuerAndMissingCredential(string key, string value)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Configuration["MachineAuthentication:Issuer"] = "https://identity.tests.localhost/";
        builder.Configuration["MachineAuthentication:ClientId"] = "test-agent";
        builder.Configuration["MachineAuthentication:ClientSecret"] = "isolated-test-secret";
        builder.Configuration[key] = value;
        builder.AddAgentAuthentication();
        await using var app = builder.Build();
        var error = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<MachineAuthenticationOptions>>().Value);
        Assert.DoesNotContain("isolated-test-secret", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("empty-id")]
    [InlineData("spaced-id")]
    [InlineData("long-id")]
    [InlineData("empty-digest")]
    [InlineData("short-digest")]
    [InlineData("nonhex-digest")]
    [InlineData("duplicate-id")]
    [InlineData("duplicate-digest")]
    [InlineData("permit")]
    [InlineData("window")]
    public async Task SourceRegistrationRejectsEveryInvalidCredentialAndRateLimit(string fault)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        const string prefix = "SourceAuthentication:Sources:";
        builder.Configuration[prefix + "0:SourceId"] = "first";
        builder.Configuration[prefix + "0:ApiKeySha256"] = new string('a', IngestionLimits.Hash);
        builder.Configuration[prefix + "1:SourceId"] = "second";
        builder.Configuration[prefix + "1:ApiKeySha256"] = new string('b', IngestionLimits.Hash);
        switch (fault)
        {
            case "empty-id": builder.Configuration[prefix + "0:SourceId"] = " "; break;
            case "spaced-id": builder.Configuration[prefix + "0:SourceId"] = " first"; break;
            case "long-id": builder.Configuration[prefix + "0:SourceId"] = new string('x', IngestionLimits.SourceId + 1); break;
            case "empty-digest": builder.Configuration[prefix + "0:ApiKeySha256"] = " "; break;
            case "short-digest": builder.Configuration[prefix + "0:ApiKeySha256"] = "abc"; break;
            case "nonhex-digest": builder.Configuration[prefix + "0:ApiKeySha256"] = new string('z', IngestionLimits.Hash); break;
            case "duplicate-id": builder.Configuration[prefix + "1:SourceId"] = "first"; break;
            case "duplicate-digest": builder.Configuration[prefix + "1:ApiKeySha256"] = new string('A', IngestionLimits.Hash); break;
            case "permit": builder.Configuration["SourceAuthentication:PermitLimit"] = "0"; break;
            case "window": builder.Configuration["SourceAuthentication:Window"] = "00:00:00"; break;
        }
        builder.AddAgentAuthentication();
        await using var app = builder.Build();
        var error = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptionsMonitor<SourceAuthenticationOptions>>()
            .Get(SourceKeyAuthenticationHandler.SchemeName));
        Assert.Contains("SourceAuthentication", error.Message, StringComparison.Ordinal);
    }
}
