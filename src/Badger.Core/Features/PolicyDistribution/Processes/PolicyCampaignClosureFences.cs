using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Processes;

/// <summary>
///     Ends a pending closure that can definitely never complete: the closure is canceled first, which fences the
///     delayed finalization against late delivery, and only then is every participant use settled as canceled, even a
///     use that was never acquired, so a delayed acquisition is refused. All effects use the deterministic command ids
///     the process driver would use, so a later driver step replays them. Nothing is inferred from missing state.
/// </summary>
sealed class PolicyCampaignClosureFences(IRequestBus bus)
{
    public async ValueTask<Result<ReceiverOutcome>> AbortAndFenceAsync(PolicyCampaignClosure closure,
        NativeFactReference source, ImmutableContentRef intentReference, string reason, IExecutionContext context,
        CancellationToken ct)
    {
        var (campaign, accepted, intent) = (closure.Campaign!, closure.Accepted!, closure.Intent!);
        var root = intent.Header.RootOperationId;
        var episode = intent.Header.Episode;
        var abortId = PolicyCampaignClosureEffects.ReceiverCommandId(source.EventId,
            nameof(AbortPolicyCampaignClosure), null, episode);
        var aborted = await bus.SendAsync(new AbortPolicyCampaignClosure(abortId, root, campaign.Stream,
            accepted.Generation, accepted.Revision, intentReference), context, ct).ConfigureAwait(false);
        if (!aborted.IsSuccess)
            return aborted;
        var evidence = aborted.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            ReceiverOutcome.Superseded superseded => superseded.Evidence,
            _ => null,
        };
        // A closure that already completed recovers forward: its own settlement releases the uses.
        if (evidence is null)
            return aborted;
        foreach (var participant in closure.Participants!)
        {
            var settlementId = PolicyCampaignClosureEffects.ReceiverCommandId(source.EventId,
                nameof(SettlePolicyCampaignParticipantCampaignClosureUse), participant.Target, episode);
            var settled = await bus.SendAsync(new SettlePolicyCampaignParticipantCampaignClosureUse(settlementId,
                evidence, participant.Requirement.SourceOwner, root, accepted.Generation, null, intentReference,
                Uuid.Parse(participant.Target, System.Globalization.CultureInfo.InvariantCulture), campaign.Id,
                participant.PersonId, SourceUseSettlementDisposition.Canceled), context, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Superseded(reason, evidence);
    }
}
