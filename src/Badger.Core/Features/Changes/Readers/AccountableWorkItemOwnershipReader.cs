using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Readers;
namespace Badger.Features.Changes.Readers;

sealed class AccountableWorkItemOwnershipReader(
    IEnumerable<IAccountableWorkItemDirectoryReader> directories,
    WorkQueueReadConsistency consistency) : IChangeImpactWorkOwnershipReader
{
    readonly IAccountableWorkItemDirectoryReader[] _directories = directories
        .OrderBy(static directory => directory.ProjectorName, StringComparer.Ordinal).ToArray();

    public async ValueTask<Result> ConfirmOwnedByProgramAsync(Uuid tenantId, Uuid programId,
        IReadOnlyCollection<Uuid> workItemIds, CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty || workItemIds is null ||
            workItemIds.Any(static id => id == Uuid.Empty) ||
            workItemIds.Distinct().Count() != workItemIds.Count)
            return InvalidWorkScope();
        if (workItemIds.Count == 0)
            return Result.Success;

        var captured = await consistency.CaptureAsync(tenantId, ct).ConfigureAwait(false);
        if (!captured.IsSuccess)
            return Result.Failure(captured.Error);

        var expected = workItemIds.ToHashSet();
        var owners = new Dictionary<Uuid, WorkCandidate>();
        foreach (var directory in _directories)
        {
            var projected = await directory.LoadProgramAsync(tenantId, programId, ct)
                .ConfigureAwait(false);
            if (!projected.IsSuccess)
                return Result.Failure(projected.Error);

            foreach (var candidate in projected.Value.Where(candidate =>
                         expected.Contains(candidate.WorkItemId)))
            {
                if (!owners.TryAdd(candidate.WorkItemId, candidate))
                    return InvalidWorkScope();
            }
        }

        var caughtUp = await consistency.ConfirmUnchangedAndCaughtUpAsync(tenantId,
            captured.Value, ct).ConfigureAwait(false);
        if (!caughtUp.IsSuccess)
            return caughtUp;
        return owners.Count == expected.Count
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "One or more impact-review work items are not present in the current tenant and program work sources.",
                isTransient: true));
    }

    static Result InvalidWorkScope() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "Impact-review work ownership is ambiguous or outside the requested scope."));
}
