using Badger.Features.AccessControl.Models;
using Badger.Features.Processes.Aggregates;
using Badger.Features.Processes.Commands;
using Badger.Features.Processes.Processes;
using Badger.Features.UserIdentities.Services;

namespace Badger.Features.Processes.Handlers;

/// <summary>Commits the operator's decision. <see cref="Reactors.ProcessQuarantineReactor"/> then applies it.</summary>
public sealed class ResolveProcessQuarantineHandler(IProcessRecordStore processes, IAggregateExecutor executor,
    TimeProvider clock) : IRequestHandler<ResolveProcessQuarantine>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ResolveProcessQuarantine> context, CancellationToken ct)
    {
        var request = context.Request;
        if (RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A process quarantine is resolved by a person."));
        if (string.IsNullOrWhiteSpace(request.ProcessKind) || string.IsNullOrWhiteSpace(request.Realm))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The exact process is required."));
        var actor = ActorReference.ForPlatformOperator(userId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
        var key = new ProcessKey(request.ProcessKind, request.Realm, request.RootOperationId, request.SourceId);
        var record = await processes.ReadAsync(key, ct).ConfigureAwait(false);
        // Once resolved, the record moves on. The owner answers a repeat from its fact before this refusal applies.
        var refusal = record is null
            ? new RequestError(RequestErrorKind.NotFound, "The process was not found.")
            : record.State != ProcessState.Quarantined || record.Version != request.QuarantinedVersion
                ? new RequestError(RequestErrorKind.Conflict, "The process is not in this quarantine. Reload the list.")
                : null;
        return await executor.ExecuteAsync(new ProcessQuarantine(key, request.QuarantinedVersion), quarantine =>
            AggregateOutcome.CommitOnSuccess(!quarantine.IsResolved && refusal is not null
                ? Result.Failure(refusal)
                : quarantine.Resolve(request.ResolutionId, request.Resolution, request.Reason, actor, clock.GetUtcNow())),
            context, ct).ConfigureAwait(false);
    }
}
