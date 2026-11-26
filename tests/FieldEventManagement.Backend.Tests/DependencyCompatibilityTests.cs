using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Stateless;

namespace FieldEventManagement.Backend.Tests;

public sealed class DependencyCompatibilityTests
{
    [Fact]
    public void StatelessRejectsAnUnconfiguredTransition()
    {
        var machine = new StateMachine<string, string>("New");
        machine.Configure("New").Permit("Assign", "Assigned");
        Assert.Contains("Assign", machine.PermittedTriggers);
        machine.Fire("Assign");
        Assert.Equal("Assigned", machine.State);
        Assert.Throws<InvalidOperationException>(() => machine.Fire("Assign"));
    }

    [Fact]
    public async Task FluentValidationUsesExplicitAsyncValidation()
    {
        var validator = new InlineValidator<string>();
        validator.RuleFor(value => value).NotEmpty();
        Assert.False((await validator.ValidateAsync("")).IsValid);
        Assert.True((await validator.ValidateAsync("valid")).IsValid);
    }

    [Fact]
    public void OpenIddictSupportsTheSelectedServerConfigurationApi()
    {
        var services = new ServiceCollection();
        var builder = services.AddOpenIddict().AddServer(options => options
            .SetTokenEndpointUris("connect/token")
            .AllowClientCredentialsFlow()
            .AddEphemeralEncryptionKey()
            .AddEphemeralSigningKey());
        Assert.NotNull(builder);
    }
}
