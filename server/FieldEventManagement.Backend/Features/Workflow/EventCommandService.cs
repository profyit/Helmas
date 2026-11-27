using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class EventCommandService(IServiceScopeFactory scopes, TimeProvider clock)
{
    public async Task<CommandResult> ExecuteAsync(Guid eventId, EventActor actor, EventCommand command, CancellationToken cancellationToken)
    {
        var validation = await new EventCommandValidator().ValidateAsync(command, cancellationToken);
        if (!validation.IsValid) return new(CommandDisposition.Invalid, Error: "Invalid command fields or concurrency token.");
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { eventId, command }, JsonSerializerOptions.Web))));
        await using var initial = scopes.CreateAsyncScope();
        var database = initial.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = await database.Users.AsNoTracking().Select(user => user.Id).ToArrayAsync(cancellationToken);
        var ids = new CommandIdentifiers(users, clock);
        var strategy = database.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            try { return await AttemptAsync(eventId, actor, command, hash, ids, cancellationToken); }
            catch (Exception exception) when (exception is DbUpdateConcurrencyException
                || exception is DbUpdateException { InnerException: SqlException { Number: DuplicateIndex or DuplicateKey } })
            {
                await using var resolution = scopes.CreateAsyncScope();
                var clean = resolution.ServiceProvider.GetRequiredService<AppDbContext>();
                return await ReplayAsync(clean, eventId, actor, command, hash, cancellationToken)
                    ?? new(CommandDisposition.Conflict, Error: "The event or request changed. Refresh before retrying.");
            }
            catch (UnauthorizedAccessException) { return new(CommandDisposition.Forbidden, Error: "This action is not permitted."); }
            catch (WorkflowConflictException)
            { return new(CommandDisposition.Conflict, Error: "The action is not valid for the current event or request. Refresh before retrying."); }
        });
    }

    private async Task<CommandResult> AttemptAsync(Guid eventId, EventActor actor, EventCommand command, string hash,
        CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await database.Users.AnyAsync(user => user.Id == actor.UserId && user.IsEnabled, cancellationToken)) return new(CommandDisposition.Forbidden);
        var replay = await ReplayAsync(database, eventId, actor, command, hash, cancellationToken);
        if (replay is not null) return replay;
        var value = await database.Events.SingleOrDefaultAsync(value => value.Id == eventId, cancellationToken);
        if (value is null || !await CanCommandAsync(database, value, actor, command.Kind, command.RequestId, cancellationToken))
            return new(CommandDisposition.NotFound);
        if (Convert.ToBase64String(value.RowVersion) != command.ExpectedVersion) return new(CommandDisposition.Conflict, Error: "The event changed. Refresh before retrying.");
        var oldTechnician = value.AssignedTechnicianId;
        var oldStatus = value.Status;
        Guid? resultId;
        if (command.Kind is EventCommandKind.CreateRequest or EventCommandKind.ApproveRequest or EventCommandKind.RejectRequest or EventCommandKind.WithdrawRequest)
            resultId = await scope.ServiceProvider.GetRequiredService<AssignmentWorkflow>().ApplyAsync(value, actor, command, ids, cancellationToken);
        else resultId = await scope.ServiceProvider.GetRequiredService<EventWorkflow>().ApplyAsync(value, actor, command, ids, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<AssignmentWorkflow>().ResolvePendingAsync(value, actor.UserId, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<WorkflowNotifications>().AddAsync(value, oldTechnician, oldStatus, actor, command, ids, cancellationToken);
        var receipt = new CommandReceipt
        {
            Id = ids.ReceiptId,
            ActorUserId = actor.UserId,
            OperationId = command.OperationId,
            CommandKind = command.Kind.ToString(),
            TargetId = eventId,
            RequestHash = hash,
            ResultId = resultId,
            ResultCode = "Completed",
            CompletedAtUtc = clock.GetUtcNow()
        };
        database.CommandReceipts.Add(receipt);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Completed(receipt);
    }

    private static async Task<CommandResult?> ReplayAsync(AppDbContext database, Guid eventId, EventActor actor,
        EventCommand command, string hash, CancellationToken cancellationToken)
    {
        var receipt = await database.CommandReceipts.AsNoTracking().SingleOrDefaultAsync(value => value.ActorUserId == actor.UserId
            && value.OperationId == command.OperationId, cancellationToken);
        if (receipt is null) return null;
        if (receipt.RequestHash != hash || receipt.TargetId != eventId || receipt.CommandKind != command.Kind.ToString())
            return new(CommandDisposition.Conflict, Error: "OperationId has already been used for different input.");
        var value = await database.Events.AsNoTracking().SingleOrDefaultAsync(value => value.Id == eventId, cancellationToken);
        if (value is null || !await CanCommandAsync(database, value, actor, command.Kind, receipt.ResultId ?? command.RequestId, cancellationToken))
            return new(CommandDisposition.NotFound);
        return Completed(receipt);
    }
    private static Task<bool> CanCommandAsync(AppDbContext database, FieldEvent value, EventActor actor,
        EventCommandKind kind, Guid? requestId, CancellationToken cancellationToken)
    {
        if (actor.Role == ActorRole.Dispatcher || value.AssignedTechnicianId == actor.UserId) return Task.FromResult(true);
        if (actor.Role != ActorRole.Technician) return Task.FromResult(false);
        if (kind == EventCommandKind.CreateRequest && value.Status == EventStatus.New && value.AssignedTechnicianId is null) return Task.FromResult(true);
        if (kind is EventCommandKind.CreateRequest or EventCommandKind.WithdrawRequest)
            return database.AssignmentRequests.AnyAsync(request => request.Id == requestId && request.TechnicianId == actor.UserId
                && request.EventId == value.Id, cancellationToken);
        return Task.FromResult(false);
    }
    private static CommandResult Completed(CommandReceipt receipt) => new(CommandDisposition.Completed, new(receipt.TargetId, receipt.ResultId, receipt.ResultCode));
    private const int DuplicateIndex = 2601;
    private const int DuplicateKey = 2627;
}
