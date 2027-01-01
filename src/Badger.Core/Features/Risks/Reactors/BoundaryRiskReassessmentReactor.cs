using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Events;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Reactors;
/// <summary>
///     Raises M0-D10 boundary-change reassessment triggers when a successor boundary version is approved, one command
///     per assessed risk of the program. The initial approval defines scope rather than changing it, so it is skipped.
/// </summary>
public sealed partial class BoundaryRiskReassessmentReactor(
    IRequestBus bus,
    IAggregateReader reader,
    IRiskDraftDirectoryReader risks,
    RiskDraftListReadConsistency consistency)
    : IReactor,
      IReactorHandler<BoundaryApproved>
{
    public const string WorkloadName = "BoundaryRiskReassessmentV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<BoundaryApproved> context,
        CancellationToken ct)
    {
        var approved = context.Trigger;
        var boundary = await reader.HydrateAsync(new SystemBoundary(approved.TenantId,
            approved.BoundaryId), ct).ConfigureAwait(false);
        if (!boundary.IsCreated || boundary.FirstApprovedVersionId == approved.DraftVersionId)
            return Result.Success;
        var reactionOutcome1 = await RiskReassessmentFanOut.SendAsync(bus, reader, risks, consistency, context, approved.Metadata.EventId,
            approved.TenantId, boundary.ProgramId, RiskStates.BoundaryChanged, approved.DraftVersionId.ToString(),
            approved.DecidedAt, null, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
