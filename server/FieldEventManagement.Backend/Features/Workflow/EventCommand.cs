using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FluentValidation;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed record EventCommand(Guid OperationId, string ExpectedVersion, EventCommandKind Kind,
    string? TechnicianId = null, EventTrigger? Trigger = null, EventPriority? Priority = null,
    string? Text = null, Guid? RequestId = null, string? RequestVersion = null);

/// <summary>
/// One command execution request. The idempotency hash is derived here instead of
/// being threaded through the service methods that compare it.
/// </summary>
public sealed record CommandRequest(Guid EventId, EventActor Actor, EventCommand Command)
{
    public string Hash => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { eventId = EventId, command = Command }, JsonSerializerOptions.Web))));
}

/// <summary>The loaded event, its request and the identifiers an application step shares.</summary>
public sealed record CommandContext(FieldEvent Value, CommandRequest Request, CommandIdentifiers Ids);

public sealed record CommandResponse(Guid EventId, Guid? ResultId, CommandResultCode ResultCode);
public enum CommandDisposition { Completed, Invalid, Forbidden, NotFound, Conflict }
public sealed record CommandResult(CommandDisposition Disposition, CommandResponse? Response = null, string? Error = null);

public sealed class EventCommandValidator : AbstractValidator<EventCommand>
{
    public EventCommandValidator()
    {
        RuleFor(value => value.OperationId).NotEqual(Guid.Empty);
        RuleFor(value => value.Kind).IsInEnum();
        RuleFor(value => value.ExpectedVersion).Must(ValidVersion);
        ConfigureAssignmentRules();
        ConfigureEventRules();
        ConfigureRequestRules();
        RuleFor(value => value).Must(OnlyRelevantFields).WithMessage("Unexpected command fields.");
    }

    private void ConfigureAssignmentRules()
    {
        RuleFor(value => value.TechnicianId).NotEmpty().MaximumLength(EventLimits.UserId)
            .When(IsAssignment);
    }

    private void ConfigureRequestRules()
    {
        RuleFor(value => value.RequestId).NotNull().NotEqual(Guid.Empty).When(IsRequestDecision);
        RuleFor(value => value.RequestVersion).Must(ValidVersion).When(IsRequestDecision);
    }
    private void ConfigureEventRules()
    {
        ConfigureTransitionRules();
        ConfigureContentRules();
    }

    private void ConfigureTransitionRules()
    {
        RuleFor(value => value.Trigger).Must(value => value is { } trigger && trigger != EventTrigger.Assign && Enum.IsDefined(trigger))
            .When(value => value.Kind == EventCommandKind.Transition);
        RuleFor(value => value.Text).MaximumLength(EventLimits.Reason).When(value => value.Kind is EventCommandKind.Transition or EventCommandKind.Reassign);
    }

    private void ConfigureContentRules()
    {
        RuleFor(value => value.Priority).Must(value => value is { } priority && Enum.IsDefined(priority))
            .When(value => value.Kind == EventCommandKind.ChangePriority);
        RuleFor(value => value.Text).NotEmpty().MaximumLength(EventLimits.Comment).When(value => value.Kind == EventCommandKind.AddComment);
    }

    private static bool IsRequestDecision(EventCommand value) => value.Kind is EventCommandKind.ApproveRequest or EventCommandKind.RejectRequest or EventCommandKind.WithdrawRequest;
    private static bool ValidVersion(string? value) => value is not null && Convert.TryFromBase64String(value, new byte[RowVersionBytes], out var size) && size == RowVersionBytes;
    private const int RowVersionBytes = EventLimits.RowVersionBytes;
    private static bool OnlyRelevantFields(EventCommand value) => ValidAssignmentFields(value) && ValidMutationFields(value);

    private static bool ValidAssignmentFields(EventCommand value) =>
        (value.TechnicianId is null || IsAssignment(value)) && ValidRequestFields(value);

    private static bool IsAssignment(EventCommand value) => value.Kind is EventCommandKind.Assign or EventCommandKind.Reassign;
    private static bool ValidRequestFields(EventCommand value) => value.RequestId is null && value.RequestVersion is null || IsRequestDecision(value);

    private static bool ValidMutationFields(EventCommand value) =>
        (value.Trigger is null || value.Kind == EventCommandKind.Transition)
        && (value.Priority is null || value.Kind == EventCommandKind.ChangePriority)
        && ValidTextFields(value);

    private static bool ValidTextFields(EventCommand value) => value.Text is null
        || value.Kind is EventCommandKind.AddComment or EventCommandKind.Transition or EventCommandKind.Reassign;
}

public sealed class WorkflowConflictException : Exception
{
    public WorkflowConflictException() { }
    public WorkflowConflictException(string? message) : base(message) { }
    public WorkflowConflictException(string? message, Exception? innerException) : base(message, innerException) { }
}
