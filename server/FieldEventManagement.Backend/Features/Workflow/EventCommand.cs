using System.Text.Json.Serialization;
using FieldEventManagement.Backend.Domain.Events;
using FluentValidation;

namespace FieldEventManagement.Backend.Features.Workflow;

[JsonConverter(typeof(JsonStringEnumConverter<EventCommandKind>))]
public enum EventCommandKind { Assign = 1, Reassign, Transition, ChangePriority, AddComment, CreateRequest, ApproveRequest, RejectRequest, WithdrawRequest }
public sealed record EventCommand(Guid OperationId, string ExpectedVersion, EventCommandKind Kind,
    string? TechnicianId = null, string? Trigger = null, string? Priority = null,
    string? Text = null, Guid? RequestId = null, string? RequestVersion = null);
public sealed record CommandResponse(Guid EventId, Guid? ResultId, string ResultCode);
public enum CommandDisposition { Completed, Invalid, Forbidden, NotFound, Conflict }
public sealed record CommandResult(CommandDisposition Disposition, CommandResponse? Response = null, string? Error = null);

public sealed class EventCommandValidator : AbstractValidator<EventCommand>
{
    public EventCommandValidator()
    {
        RuleFor(value => value.OperationId).NotEqual(Guid.Empty);
        RuleFor(value => value.Kind).IsInEnum();
        RuleFor(value => value.ExpectedVersion).Must(ValidVersion);
        RuleFor(value => value.TechnicianId).NotEmpty().MaximumLength(EventLimits.UserId)
            .When(value => value.Kind is EventCommandKind.Assign or EventCommandKind.Reassign);
        RuleFor(value => value.Trigger).Must(value => Enum.TryParse<EventTrigger>(value, out var parsed)
            && Enum.IsDefined(parsed) && parsed != EventTrigger.Assign && parsed.ToString() == value)
            .When(value => value.Kind == EventCommandKind.Transition);
        RuleFor(value => value.Priority).Must(value => Enum.TryParse<EventPriority>(value, out var parsed)
            && Enum.IsDefined(parsed) && parsed.ToString() == value).When(value => value.Kind == EventCommandKind.ChangePriority);
        RuleFor(value => value.Text).NotEmpty().MaximumLength(EventLimits.Comment).When(value => value.Kind == EventCommandKind.AddComment);
        RuleFor(value => value.Text).MaximumLength(EventLimits.Reason).When(value => value.Kind is EventCommandKind.Transition or EventCommandKind.Reassign);
        RuleFor(value => value.RequestId).NotNull().NotEqual(Guid.Empty).When(IsRequestDecision);
        RuleFor(value => value.RequestVersion).Must(ValidVersion).When(IsRequestDecision);
        RuleFor(value => value).Must(OnlyRelevantFields).WithMessage("Unexpected command fields.");
    }
    private static bool IsRequestDecision(EventCommand value) => value.Kind is EventCommandKind.ApproveRequest or EventCommandKind.RejectRequest or EventCommandKind.WithdrawRequest;
    private static bool ValidVersion(string? value) => value is not null && Convert.TryFromBase64String(value, new byte[RowVersionBytes], out var size) && size == RowVersionBytes;
    private const int RowVersionBytes = 8;
    private static bool OnlyRelevantFields(EventCommand value) =>
        (value.TechnicianId is null || value.Kind is EventCommandKind.Assign or EventCommandKind.Reassign)
        && (value.Trigger is null || value.Kind == EventCommandKind.Transition)
        && (value.Priority is null || value.Kind == EventCommandKind.ChangePriority)
        && (value.Text is null || value.Kind is EventCommandKind.AddComment or EventCommandKind.Transition or EventCommandKind.Reassign)
        && (value.RequestId is null && value.RequestVersion is null || IsRequestDecision(value));
}

public sealed class WorkflowConflictException : Exception
{
    public WorkflowConflictException() { }
    public WorkflowConflictException(string? message) : base(message) { }
    public WorkflowConflictException(string? message, Exception? innerException) : base(message, innerException) { }
}
