using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Rules;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>
///     Opens exact selected handoff versions to the assigned advisor or scoped guest at the expected handoff revision.
///     Every selected source must still be current. The expected revision is a fact of the handoff stream, so the
///     selection that was checked is exactly the selection that is shared.
/// </summary>
public sealed class MarkAdvisorHandoffReadyForReviewHandler(AdvisorUnitOperation operation,
    AdvisorHandoffReader handoffs, IAdvisorRecordVersionResolver recordVersions, TimeProvider clock)
    : IRequestHandler<MarkAdvisorHandoffReadyForReview>
{
    const string CommandKind = "MarkAdvisorHandoffReadyForReview";

    public ValueTask<Result> HandleAsync(IRequestContext<MarkAdvisorHandoffReadyForReview> context,
        CancellationToken ct) =>
        AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result> HandleCoreAsync(IRequestContext<MarkAdvisorHandoffReadyForReview> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!AdvisorHandoffCommandActor.TryGet(context, request.TenantId, out var actor))
            return AdvisorHandoffRules.Forbidden("Sharing an advisor handoff requires a personal HTTP actor.");
        if (request.CommandId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.HandoffId == Uuid.Empty ||
            request.ExpectedRevision < 0)
            return AdvisorHandoffRules.Invalid(
                "Sharing an advisor handoff requires command, program and handoff identities and a non-negative expected revision.");

        var now = clock.GetUtcNow();
        var owner = new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId).Stream;
        var provenance = AdvisorContent.Provenance(request.CommandId, CommandKind, owner, actor,
            (ulong)request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);

        return await operation.ExecuteAsync<AdvisorHandoff>(context, request.TenantId, provenance,
            () => new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId, request.CommandId),
            handoff => handoff.Acceptance,
            async (hydrated, token) =>
            {
                if (!AdvisorHandoffRules.InProgram(hydrated, request.ProgramId))
                    return AdvisorHandoffRules.NotFound();
                // A stale revision or another state is reported by the owner guard.
                if (hydrated.Revision != request.ExpectedRevision || !hydrated.IsOpen)
                    return Result.Success;
                var current = await handoffs.ReadAsync(hydrated, request.TenantId, token).ConfigureAwait(false);
                return await recordVersions.RequireCurrentAsync(request.TenantId, request.ProgramId, current.Selection,
                    token).ConfigureAwait(false);
            },
            handoff => AdvisorHandoffRules.InProgram(handoff, request.ProgramId)
                ? handoff.PrepareReady(request.ExpectedRevision, DateOnly.FromDateTime(now.UtcDateTime))
                : AdvisorHandoffRules.NotFound(),
            (handoff, frozen, result) => handoff.MarkReady(provenance, actor, now, frozen, result), ct)
            .ConfigureAwait(false);
    }
}
