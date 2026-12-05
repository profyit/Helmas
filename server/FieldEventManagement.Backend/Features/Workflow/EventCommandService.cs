using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class EventCommandService(IServiceScopeFactory scopes, TimeProvider clock)
{
    /// <summary>Executes or replays an actor-scoped operation, preserving generated identities across SQL retries.</summary>
    public async Task<CommandResult> ExecuteAsync(CommandRequest request, CancellationToken cancellationToken)
    {
        var validation = await new EventCommandValidator().ValidateAsync(request.Command, cancellationToken);
        if (!validation.IsValid) return new(CommandDisposition.Invalid, Error: "Invalid command fields or concurrency token.");
        await using var initial = scopes.CreateAsyncScope();
        var database = initial.ServiceProvider.GetRequiredService<AppDbContext>();
        var ids = new CommandIdentifiers(clock);
        var strategy = database.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            try { return await AttemptAsync(request, ids, cancellationToken); }
            catch (Exception exception) when (exception is DbUpdateConcurrencyException
                || exception is DbUpdateException { InnerException: SqlException { Number: DuplicateIndex or DuplicateKey } })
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
    }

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
            var completed = await ReplayAsync(database, request, ids, cancellationToken);
            if (completed is not null) return completed;
            return new(CommandDisposition.Conflict, Error: "The event changed. Refresh before retrying.");
        }
        var oldTechnician = value.AssignedTechnicianId;
        var oldStatus = value.Status;
        Guid? resultId;
        if (request.Command.Kind is EventCommandKind.CreateRequest or EventCommandKind.ApproveRequest or EventCommandKind.RejectRequest or EventCommandKind.WithdrawRequest)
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

    /// <summary>Rechecks target access before replay; reusing an operation ID with different input conflicts.</summary>
    private static async Task<CommandResult?> ReplayAsync(AppDbContext database, CommandRequest request,
        CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        var receipt = await database.CommandReceipts.AsNoTracking().SingleOrDefaultAsync(value => value.ActorUserId == request.Actor.UserId
            && value.OperationId == request.Command.OperationId, cancellationToken);
        if (receipt is null) return null;
        if (receipt.RequestHash != request.Hash || receipt.TargetId != request.EventId || receipt.CommandKind != request.Command.Kind)
            return new(CommandDisposition.Conflict, Error: "OperationId has already been used for different input.");
        var value = await database.Events.AsNoTracking().SingleOrDefaultAsync(value => value.Id == request.EventId, cancellationToken);
        if (value is null || !await CanCommandAsync(database, new CommandContext(value, request, ids), receipt.ResultId ?? request.Command.RequestId, cancellationToken))
            return new(CommandDisposition.NotFound);
        return Completed(receipt);
    }
    private static Task<bool> CanCommandAsync(AppDbContext database, CommandContext context, Guid? requestId, CancellationToken cancellationToken)
    {
        var actor = context.Request.Actor;
        var value = context.Value;
        if (actor.Role == ActorRole.Dispatcher || value.AssignedTechnicianId == actor.UserId) return Task.FromResult(true);
        if (actor.Role != ActorRole.Technician) return Task.FromResult(false);
        return context.Request.Command.Kind switch
        {
            EventCommandKind.CreateRequest when value.Status == EventStatus.New && value.AssignedTechnicianId is null => Task.FromResult(true),
            EventCommandKind.CreateRequest or EventCommandKind.WithdrawRequest => OwnsRequestAsync(database, context, requestId, cancellationToken),
            _ => Task.FromResult(false)
        };
    }

    private static Task<bool> OwnsRequestAsync(AppDbContext database, CommandContext context, Guid? requestId, CancellationToken cancellationToken) =>
        database.AssignmentRequests.AnyAsync(request => request.Id == requestId && request.TechnicianId == context.Request.Actor.UserId
            && request.EventId == context.Value.Id, cancellationToken);
    private static CommandResult Completed(CommandReceipt receipt) => new(CommandDisposition.Completed, new(receipt.TargetId, receipt.ResultId, receipt.ResultCode));
    private const int DuplicateIndex = 2601;
    private const int DuplicateKey = 2627;
}
