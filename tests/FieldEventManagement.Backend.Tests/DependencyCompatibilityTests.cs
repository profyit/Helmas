using FluentValidation;
using Stateless;
using Stateless.Graph;

namespace FieldEventManagement.Backend.Tests;

public sealed class DependencyCompatibilityTests
{
    [Fact]
    public void StatelessRejectsAnUnconfiguredTransition()
    {
        var machine = new StateMachine<string, string>("New");
        machine.Configure("New").Permit("Assign", "Assigned");
        Assert.Contains("Assign", machine.PermittedTriggers);
        var graph = UmlDotGraph.Format(machine.GetInfo());
        Assert.Contains("digraph", graph);
        Assert.Contains("Assign", graph);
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
}
