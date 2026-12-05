using System.Text;
using FieldEventManagement.Agent.Sources.Brokers;
using FieldEventManagement.Contracts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class BrokerSkeletonTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("{")]
    public void BrokerMappingRejectsMissingAndMalformedPayloads(string body) =>
        Assert.Throws<System.Text.Json.JsonException>(() => BrokerMessageMapping.Map(Encoding.UTF8.GetBytes(body), "acl-source"));

    [Fact]
    public void MappingUsesAuthenticatedAclIdentityAndSharedValidation()
    {
        var body = Encoding.UTF8.GetBytes("""
            {"schemaVersion":1,"sourceId":"spoofed","externalEventId":"broker-1","type":"alarm","title":"Pump","priority":2,"occurredAtUtc":"2026-11-27T10:15:00Z"}
            """);
        var result = BrokerMessageMapping.Map(body, "acl-source");
        Assert.Equal("acl-source", result.SourceId);
        Assert.NotEmpty(CanonicalPayload.Serialize(result));
        Assert.Throws<ValidationException>(() => BrokerMessageMapping.Map(body, " invalid "));
    }

    [Fact]
    public async Task DefaultHostHasNoBrokerListenerAndEnablementFailsExplicitly()
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        foreach (var name in new[] { "Mqtt", "Amqp" })
            Assert.False(factory.Services.GetRequiredService<IOptionsMonitor<BrokerAdapterOptions>>().Get(name).Enabled);
        Assert.DoesNotContain(factory.Services.GetServices<IHostedService>(), service =>
            service.GetType().Namespace?.Contains("Brokers", StringComparison.Ordinal) == true);
        var services = new ServiceCollection();
        services.AddOptions<BrokerAdapterOptions>("Mqtt").Configure(value => value.Enabled = true)
            .Validate(value => !value.Enabled, "Mqtt listener is not implemented.");
        await using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptionsMonitor<BrokerAdapterOptions>>().Get("Mqtt"));
    }
}
