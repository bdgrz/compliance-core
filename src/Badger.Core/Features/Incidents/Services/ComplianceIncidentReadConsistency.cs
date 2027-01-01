using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Projections;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Incidents.Aggregates;
namespace Badger.Features.Incidents.Services;

/// <summary>Fences verified scoped details and current restricted authorization against a later owner change.</summary>
public sealed class ComplianceIncidentReadConsistency(IAggregateReader reader)
{
    public async ValueTask<Result> ConfirmAsync(ComplianceIncidentReadSnapshot snapshot, CancellationToken ct)
    {
        var owner = snapshot.Owner;
        var current = await reader.HydrateAsync(new ComplianceIncident(owner.TenantId, owner.ProgramId, owner.Id), ct).ConfigureAwait(false);
        return current.NativeSequence == owner.NativeSequence && current.CommittedStreamPosition == owner.CommittedStreamPosition
            ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The incident changed while its exact authorized source was composed. Retry the query.", true));
    }
}
