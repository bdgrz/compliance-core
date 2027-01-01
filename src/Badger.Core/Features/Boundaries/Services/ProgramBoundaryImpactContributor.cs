using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Boundaries.Models;
using Badger.Features.NamedRecords.Processes;
namespace Badger.Features.Boundaries.Services;

public sealed class ProgramBoundaryImpactContributor : IBoundaryImpactContributor
{
    public string Context => "programs";

    public ValueTask<Result<BoundaryImpactContribution>> ContributeAsync(BoundaryView boundary,
        IReadOnlyList<BoundaryChange> changes, CancellationToken ct)
    {
        IReadOnlyList<BoundaryAffectedRecord> records =
            boundary.LatestApprovedVersion is not null && changes.Count > 0
                ? [new BoundaryAffectedRecord(boundary.TenantId, Context,
                    "program", boundary.ProgramId,
                    "The approved scope used by this program would change.")]
                : [];
        return ValueTask.FromResult(Result<BoundaryImpactContribution>.Success(
            new BoundaryImpactContribution(Context, records, true)));
    }
}
