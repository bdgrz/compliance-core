using System.Globalization;
using Badger.Execution.Persistence;
using Badger.Features.AccessControl.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;

namespace Badger.Features.Processes.Aggregates;

/// <summary>
///     Owns the single decision that ends one quarantine of one process. A process that is quarantined again has a later
///     version and therefore another owner, so every stream holds at most one fact.
/// </summary>
public sealed class ProcessQuarantine : Aggregate
{
    public const string Area = "process-quarantines";
    readonly ProcessKey _process;
    readonly long _quarantinedVersion;
    ProcessQuarantineResolved? _resolved;

    public ProcessQuarantine(ProcessKey process, long quarantinedVersion) : base(IdFor(process, quarantinedVersion),
        new EventStreamAddress("bdgrz", Area, IdFor(process, quarantinedVersion).ToString()))
    {
        _process = process;
        _quarantinedVersion = quarantinedVersion;
        On<ProcessQuarantineResolved>(ev => _resolved = ev);
    }

    public bool IsResolved => _resolved is not null;

    public static Uuid IdFor(ProcessKey process, long quarantinedVersion)
    {
        ArgumentNullException.ThrowIfNull(process);
        return AggregateIdentity.Create("ProcessQuarantine", process.ProcessKind, process.Realm, process.RootOperationId,
            process.SourceId, quarantinedVersion.ToString(CultureInfo.InvariantCulture));
    }

    public Result Resolve(Uuid resolutionId, string resolution, string reason, ActorReference actor, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (_resolved is { } prior)
            return prior.ResolutionId == resolutionId && prior.Resolution == resolution &&
                   prior.Reason == reason?.Trim() && prior.ResolvedBy.Kind == actor.Kind && prior.ResolvedBy.Id == actor.Id
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict, "This quarantine was already resolved."));
        if (resolutionId == Uuid.Empty || !ProcessQuarantineResolutions.IsKnown(resolution) ||
            string.IsNullOrWhiteSpace(reason))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A quarantine is resolved with an ID, resume or abort, and a reason."));
        var resolved = new ProcessQuarantineResolved(resolutionId, _process.ProcessKind, _process.Realm,
            _process.RootOperationId, _process.SourceId, _quarantinedVersion, resolution, reason.Trim(), actor, at);
        if (DomainEventPayload.Size(resolved) > DomainEventPayload.MaximumBytes)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The reason is too long."));
        RaiseEvent(resolved);
        return Result.Success;
    }
}
