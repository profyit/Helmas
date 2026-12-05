using System.Diagnostics;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed partial class EventCommandService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<EventCommandService> logger)
{
    /// <summary>Executes or replays an actor-scoped operation, preserving generated identities across SQL retries.</summary>
    public async Task<CommandResult> ExecuteAsync(CommandRequest request, CancellationToken cancellationToken)
    {
        using var activity = TelemetryRegistration.Activities.StartActivity("workflow.command");
        activity?.SetTag("workflow.command_kind", request.Command.Kind.ToString());
        var validation = await new EventCommandValidator().ValidateAsync(request.Command, cancellationToken);
        if (!validation.IsValid) return Record(request, new(CommandDisposition.Invalid, Error: "Invalid command fields or concurrency token."), activity);
        await using var initial = scopes.CreateAsyncScope();
        var database = initial.ServiceProvider.GetRequiredService<AppDbContext>();
        var ids = new CommandIdentifiers(clock);
        var strategy = database.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(async () =>
        {
            try { return await AttemptAsync(request, ids, cancellationToken); }
            catch (Exception exception) when (exception is DbUpdateConcurrencyException
                || exception is DbUpdateException update && BackendStorage.IsUniqueViolation(update))
            {
                await using var resolution = scopes.CreateAsyncScope();
                var clean = resolution.ServiceProvider.GetRequiredService<AppDbContext>();
                return await ReplayAsync(clean, request, ids, cancellationToken)
                    ?? new(CommandDisposition.Conflict, Error: "The event or request changed. Refresh before retrying.");
            }
            catch (UnauthorizedAccessException) { return new(CommandDisposition.Forbidden, Error: "This action is not permitted."); }
            catch (WorkflowConflictException)
            { return new(CommandDisposition.Conflict, Error: "The action is not valid for the current event or request. Refresh before retrying."); }
        });
        return Record(request, result, activity);
    }

    private CommandResult Record(CommandRequest request, CommandResult result, Activity? activity)
    {
        activity?.SetTag("workflow.disposition", result.Disposition.ToString());
        TelemetryRegistration.WorkflowCommands.Add(1,
            new("command_kind", request.Command.Kind.ToString()), new("disposition", result.Disposition.ToString()));
        if (result.Disposition == CommandDisposition.Conflict)
            LogCommandConflict(logger, request.Command.Kind, request.EventId, result.Error);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Workflow command {CommandKind} conflicted for event {EventId}: {Error}")]
    private static partial void LogCommandConflict(ILogger logger, EventCommandKind commandKind, Guid eventId, string? error);

    /// <summary>Commits domain changes, history, notifications, outbox work and the replay receipt in one transaction.</summary>
    private async Task<CommandResult> AttemptAsync(CommandRequest request, CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await database.Users.AnyAsync(user => user.Id == request.Actor.UserId && user.IsEnabled, cancellationToken)) return new(CommandDisposition.Forbidden);
        var replay = await ReplayAsync(database, request, ids, cancellationToken);
        if (replay is not null) return replay;
        var value = await database.Events.SingleOrDefaultAsync(value => value.Id == request.EventId, cancellationToken);
        if (value is null) return new(CommandDisposition.NotFound);
        var context = new CommandContext(value, request, ids);
        if (!await CanCommandAsync(database, context, request.Command.RequestId, cancellationToken)) return new(CommandDisposition.NotFound);
        if (Convert.ToBase64String(value.RowVersion) != request.Command.ExpectedVersion)
        {
            // The winner may have committed between this operation's replay check and this read;
            // an identical operation then replays its recorded result instead of conflicting.
            return await ResolveVersionConflictAsync(database, request, ids, cancellationToken);
        }
        var oldTechnician = value.AssignedTechnicianId;
        var oldStatus = value.Status;
        Guid? resultId;
        if (IsAssignmentCommand(request.Command.Kind))
            resultId = await scope.ServiceProvider.GetRequiredService<AssignmentWorkflow>().ApplyAsync(context, cancellationToken);
        else resultId = await scope.ServiceProvider.GetRequiredService<EventWorkflow>().ApplyAsync(context, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<AssignmentWorkflow>().ResolvePendingAsync(value, request.Actor.UserId, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<WorkflowNotifications>().AddAsync(context, oldTechnician, oldStatus, cancellationToken);
        var receipt = new CommandReceipt
        {
            Id = ids.ReceiptId,
            ActorUserId = request.Actor.UserId,
            OperationId = request.Command.OperationId,
            CommandKind = request.Command.Kind,
            TargetId = request.EventId,
            RequestHash = request.Hash,
            ResultId = resultId,
            ResultCode = CommandResultCode.Completed,
            CompletedAtUtc = clock.GetUtcNow()
        };
        database.CommandReceipts.Add(receipt);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Completed(receipt);
    }

    private static async Task<CommandResult> ResolveVersionConflictAsync(AppDbContext database, CommandRequest request,
        CommandIdentifiers ids, CancellationToken cancellationToken) =>
        await ReplayAsync(database, request, ids, cancellationToken)
            ?? new(CommandDisposition.Conflict, Error: "The event changed. Refresh before retrying.");

    /// <summary>Rechecks target access before replay; reusing an operation ID with different input conflicts.</summary>
    private static async Task<CommandResult?> ReplayAsync(AppDbContext database, CommandRequest request,
        CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        var receipt = await database.CommandReceipts.AsNoTracking().SingleOrDefaultAsync(value => value.ActorUserId == request.Actor.UserId
            && value.OperationId == request.Command.OperationId, cancellationToken);
        if (receipt is null) return null;
        if (!MatchesReceipt(receipt, request))
            return new(CommandDisposition.Conflict, Error: "OperationId has already been used for different input.");
        var value = await database.Events.AsNoTracking().SingleOrDefaultAsync(value => value.Id == request.EventId, cancellationToken);
        if (value is null || !await CanCommandAsync(database, new CommandContext(value, request, ids), receipt.ResultId ?? request.Command.RequestId, cancellationToken))
            return new(CommandDisposition.NotFound);
        return Completed(receipt);
    }

    private static bool MatchesReceipt(CommandReceipt receipt, CommandRequest request) =>
        receipt.RequestHash == request.Hash && receipt.TargetId == request.EventId && receipt.CommandKind == request.Command.Kind;
    private static readonly EventCommandKind[] AssignmentCommands = [EventCommandKind.CreateRequest, EventCommandKind.ApproveRequest,
        EventCommandKind.RejectRequest, EventCommandKind.WithdrawRequest];
    private static bool IsAssignmentCommand(EventCommandKind kind) => AssignmentCommands.Contains(kind);
    private static Task<bool> CanCommandAsync(AppDbContext database, CommandContext context, Guid? requestId, CancellationToken cancellationToken)
    {
        if (HasDirectAccess(context)) return Task.FromResult(true);
        if (context.Request.Actor.Role != ActorRole.Technician) return Task.FromResult(false);
        return CanRequestAsync(database, context, requestId, cancellationToken);
    }

    private static bool HasDirectAccess(CommandContext context) => context.Request.Actor.Role == ActorRole.Dispatcher
        || context.Value.AssignedTechnicianId == context.Request.Actor.UserId;

    private static Task<bool> CanRequestAsync(AppDbContext database, CommandContext context, Guid? requestId, CancellationToken cancellationToken) =>
        context.Request.Command.Kind switch
        {
            EventCommandKind.CreateRequest when context.Value.Status == EventStatus.New && context.Value.AssignedTechnicianId is null => Task.FromResult(true),
            EventCommandKind.CreateRequest or EventCommandKind.WithdrawRequest => OwnsRequestAsync(database, context, requestId, cancellationToken),
            _ => Task.FromResult(false)
        };

    private static Task<bool> OwnsRequestAsync(AppDbContext database, CommandContext context, Guid? requestId, CancellationToken cancellationToken) =>
        database.AssignmentRequests.AnyAsync(request => request.Id == requestId && request.TechnicianId == context.Request.Actor.UserId
            && request.EventId == context.Value.Id, cancellationToken);
    private static CommandResult Completed(CommandReceipt receipt) => new(CommandDisposition.Completed, new(receipt.TargetId, receipt.ResultId, receipt.ResultCode));
}
