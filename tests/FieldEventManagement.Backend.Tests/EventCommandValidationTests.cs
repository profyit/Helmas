using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Workflow;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class EventCommandValidationTests
{
    private const string Version = "AAAAAAAAAAE=";

    [Theory]
    [InlineData(EventCommandKind.Assign)]
    [InlineData(EventCommandKind.Reassign)]
    [InlineData(EventCommandKind.Transition)]
    [InlineData(EventCommandKind.ChangePriority)]
    [InlineData(EventCommandKind.AddComment)]
    [InlineData(EventCommandKind.CreateRequest)]
    [InlineData(EventCommandKind.ApproveRequest)]
    [InlineData(EventCommandKind.RejectRequest)]
    [InlineData(EventCommandKind.WithdrawRequest)]
    public async Task EachPublishedCommandHasAValidMinimalForm(EventCommandKind kind) =>
        Assert.True((await new EventCommandValidator().ValidateAsync(Valid(kind))).IsValid);

    [Theory]
    [InlineData(EventCommandKind.Assign, "TechnicianId")]
    [InlineData(EventCommandKind.Reassign, "TechnicianId")]
    [InlineData(EventCommandKind.Transition, "Trigger")]
    [InlineData(EventCommandKind.ChangePriority, "Priority")]
    [InlineData(EventCommandKind.AddComment, "Text")]
    [InlineData(EventCommandKind.ApproveRequest, "RequestId")]
    [InlineData(EventCommandKind.RejectRequest, "RequestId")]
    [InlineData(EventCommandKind.WithdrawRequest, "RequestId")]
    public async Task CommandSpecificFieldsCannotBeOmitted(EventCommandKind kind, string field)
    {
        var valid = Valid(kind);
        var input = field switch
        {
            "TechnicianId" => valid with { TechnicianId = null },
            "Trigger" => valid with { Trigger = null },
            "Priority" => valid with { Priority = null },
            "Text" => valid with { Text = "" },
            "RequestId" => valid with { RequestId = null },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        var result = await new EventCommandValidator().ValidateAsync(input);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == field);
    }

    [Theory]
    [InlineData("operation")]
    [InlineData("version-format")]
    [InlineData("version-size")]
    [InlineData("unknown-kind")]
    [InlineData("unknown-trigger")]
    [InlineData("assign-trigger")]
    [InlineData("unknown-priority")]
    [InlineData("request-version")]
    [InlineData("empty-request")]
    [InlineData("comment-length")]
    [InlineData("reason-length")]
    [InlineData("technician-length")]
    public async Task InvalidIdentityVersionsEnumsAndTextAreRejected(string fault)
    {
        var input = fault switch
        {
            "operation" => Valid(EventCommandKind.CreateRequest) with { OperationId = Guid.Empty },
            "version-format" => Valid(EventCommandKind.CreateRequest) with { ExpectedVersion = "not-base64" },
            "version-size" => Valid(EventCommandKind.CreateRequest) with { ExpectedVersion = Convert.ToBase64String(new byte[7]) },
            "unknown-kind" => new EventCommand(Guid.NewGuid(), Version, (EventCommandKind)99),
            "unknown-trigger" => Valid(EventCommandKind.Transition) with { Trigger = (EventTrigger)99 },
            "assign-trigger" => Valid(EventCommandKind.Transition) with { Trigger = EventTrigger.Assign },
            "unknown-priority" => Valid(EventCommandKind.ChangePriority) with { Priority = (EventPriority)99 },
            "request-version" => Valid(EventCommandKind.ApproveRequest) with { RequestVersion = "" },
            "empty-request" => Valid(EventCommandKind.RejectRequest) with { RequestId = Guid.Empty },
            "comment-length" => Valid(EventCommandKind.AddComment) with { Text = new string('x', EventLimits.Comment + 1) },
            "reason-length" => Valid(EventCommandKind.Transition) with { Text = new string('x', EventLimits.Reason + 1) },
            "technician-length" => Valid(EventCommandKind.Assign) with { TechnicianId = new string('x', EventLimits.UserId + 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(fault))
        };
        Assert.False((await new EventCommandValidator().ValidateAsync(input)).IsValid);
    }

    [Theory]
    [InlineData("technician")]
    [InlineData("trigger")]
    [InlineData("priority")]
    [InlineData("text")]
    [InlineData("request-id")]
    [InlineData("request-version")]
    public async Task UnrelatedFieldsCannotSmuggleAdditionalOperationsIntoACommand(string field)
    {
        var valid = Valid(EventCommandKind.CreateRequest);
        var input = field switch
        {
            "technician" => valid with { TechnicianId = "tech" },
            "trigger" => valid with { Trigger = EventTrigger.Start },
            "priority" => valid with { Priority = EventPriority.High },
            "text" => valid with { Text = "unexpected" },
            "request-id" => valid with { RequestId = Guid.NewGuid() },
            "request-version" => valid with { RequestVersion = Version },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        var result = await new EventCommandValidator().ValidateAsync(input);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage == "Unexpected command fields.");
    }

    private static EventCommand Valid(EventCommandKind kind)
    {
        var command = new EventCommand(Guid.NewGuid(), Version, kind);
        return kind switch
        {
            EventCommandKind.Assign or EventCommandKind.Reassign => command with { TechnicianId = "technician" },
            EventCommandKind.Transition => command with { Trigger = EventTrigger.Start },
            EventCommandKind.ChangePriority => command with { Priority = EventPriority.High },
            EventCommandKind.AddComment => command with { Text = "Observed pressure loss" },
            EventCommandKind.ApproveRequest or EventCommandKind.RejectRequest or EventCommandKind.WithdrawRequest =>
                command with { RequestId = Guid.NewGuid(), RequestVersion = Version },
            _ => command
        };
    }
}
