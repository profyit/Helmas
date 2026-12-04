using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Workflow;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class DependencyCompatibilityTests
{
    [Fact]
    public void StatelessRejectsAnUnconfiguredTransition()
    {
        var machine = EventStateMachine.Create(EventStatus.Waiting);
        Assert.Contains(EventTrigger.Resume, machine.PermittedTriggers);
        Assert.DoesNotContain(EventTrigger.Close, machine.PermittedTriggers);
        machine.Fire(EventTrigger.Resume);
        Assert.Equal(EventStatus.InProgress, machine.State);
        Assert.Throws<InvalidOperationException>(() => machine.Fire(EventTrigger.Assign));
    }

    [Fact]
    public async Task FluentValidationUsesExplicitAsyncValidation()
    {
        var validator = new EventCommandValidator();
        var command = new EventCommand(Guid.NewGuid(), Convert.ToBase64String(new byte[8]), EventCommandKind.AddComment, Text: "Field observation");
        Assert.True((await validator.ValidateAsync(command)).IsValid);
        var invalid = await validator.ValidateAsync(command with { Text = "" });
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, error => error.PropertyName == nameof(EventCommand.Text));
    }
}
