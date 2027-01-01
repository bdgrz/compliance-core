using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     Ends a pending professional-duty change that can definitely never apply: the change is rejected first, which
///     fences claim and apply against late delivery, and only then is the staff use settled as canceled, even when it
///     was never acquired, so a delayed acquisition is refused. Both effects use the deterministic command ids the
///     process driver would use, so a later driver step replays them. Nothing is inferred from missing native state.
/// </summary>
sealed class ProfessionalDutyFences(IRequestBus bus)
{
    public async ValueTask<Result<ReceiverOutcome>> RejectAndFenceAsync(ProfessionalDutyChange change,
        NativeFactReference source, ImmutableContentRef intentReference, string reason, IExecutionContext context,
        CancellationToken ct)
    {
        var (owner, intent, evidence) = (change.Owner!, change.Intent!, change.Evidence!);
        var assertionId = intent.VerifiedAssertionId;
        var episode = intent.Header.Episode;
        var rejectionId = ProfessionalDutyEffects.ReceiverCommandId(source.EventId,
            nameof(RejectProfessionalDutyChange), null, episode);
        var rejected = await bus.SendAsync(new RejectProfessionalDutyChange(rejectionId, assertionId, owner.Stream,
            ProfessionalDutyEffects.Generation, 0, intentReference), context, ct).ConfigureAwait(false);
        if (!rejected.IsSuccess)
            return rejected;
        var evidenceFact = rejected.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            ReceiverOutcome.Superseded superseded => superseded.Evidence,
            _ => null,
        };
        // A change that already applied recovers forward: its own settlement releases the use.
        if (evidenceFact is null)
            return rejected;
        if (intent.StaffEligibility is { } requirement)
        {
            var target = ProfessionalDutyTarget.For(intent, evidence);
            var settlementId = ProfessionalDutyEffects.ReceiverCommandId(source.EventId,
                nameof(SettleFirmStaffProfessionalDutyUse), target.ToString(), episode);
            var settled = await bus.SendAsync(new SettleFirmStaffProfessionalDutyUse(settlementId, source,
                requirement.SourceOwner, assertionId, ProfessionalDutyEffects.Generation, null, intentReference,
                target.StaffMemberId, intent.DesignationId, SourceUseSettlementDisposition.Canceled), context, ct)
                .ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Superseded(reason, evidenceFact);
    }
}
