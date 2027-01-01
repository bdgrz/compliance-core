using Cntryl.Portia;
using SystemDescriptionAggregate = Badger.Features.SystemDescription.Aggregates.SystemDescription;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Services;

/// <summary>Authoritative scoped native/physical source fence; no missing projection is mistaken for absence.</summary>
public sealed class SystemDescriptionReadConsistency(IAggregateReader reader)
{
    public async ValueTask<Result> ConfirmAsync(SystemDescriptionReadSnapshot snapshot, CancellationToken ct)
    {
        var current = await reader.HydrateAsync(new SystemDescriptionAggregate(snapshot.TenantId, snapshot.ProgramId, snapshot.Id), ct).ConfigureAwait(false);
        return current.NativeSequence == snapshot.Owner.NativeSequence && current.CommittedStreamPosition == snapshot.Owner.CommittedStreamPosition
            ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The description source changed while its response was composed. Retry the query.", true));
    }
}
