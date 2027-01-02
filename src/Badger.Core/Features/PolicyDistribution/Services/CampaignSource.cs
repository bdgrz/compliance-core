using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.History;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.PolicyDistribution.Projections;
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
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.PolicyDistribution.Services;

/// <summary>
///     Loads a campaign as its owner and participants say it is. The campaign owner is hydrated first; its audience
///     and teams are read from verified immutable content, and only the participants that have an admitted result are
///     hydrated, because only they can have an applied result.
/// </summary>
public sealed class CampaignSource(IAggregateReader reader, IImmutableContentStore content, IDomainEventReader events)
{
    internal async ValueTask<Result<PolicyDistributionCampaign>> ReadOwnerAsync(Uuid tenantId, Uuid programId,
        Uuid campaignId, Uuid selectedLogicalId, CancellationToken ct)
    {
        var owner = await reader.HydrateAsync(new PolicyDistributionCampaign(tenantId, campaignId, selectedLogicalId), ct)
            .ConfigureAwait(false);
        _ = await PolicyCampaignHistory.ReadAsync(owner, events, ct).ConfigureAwait(false);
        return owner.IsLaunched && owner.ProgramId == programId
            ? Result<PolicyDistributionCampaign>.Success(owner)
            : Result<PolicyDistributionCampaign>.Failure(new RequestError(RequestErrorKind.NotFound, "The campaign was not found."));
    }

    internal async ValueTask<Result<CampaignState>> ReadAsync(Uuid tenantId, Uuid programId, Uuid campaignId,
        CancellationToken ct, Uuid selectedLogicalId = default)
    {
        var campaign = await reader.HydrateAsync(new PolicyDistributionCampaign(tenantId, campaignId,
            selectedLogicalId), ct).ConfigureAwait(false);
        return campaign.IsLaunched && campaign.ProgramId == programId
            ? await StateOfAsync(campaign, ct).ConfigureAwait(false)
            : Result<CampaignState>.Failure(new RequestError(RequestErrorKind.NotFound, "The campaign was not found."));
    }

    /// <summary>
    ///     Reads the campaign's own facts and audience without hydrating any participant. Every rule that admits one
    ///     person's result decides from these alone, so its cost must not grow with the results of everybody else.
    ///     The applied results, and therefore the totals, of this state are empty.
    /// </summary>
    internal ValueTask<Result<CampaignState>> AdmissionStateOfAsync(PolicyDistributionCampaign campaign,
        CancellationToken ct) => StateOfAsync(campaign, false, ct);

    internal ValueTask<Result<CampaignState>> StateOfAsync(PolicyDistributionCampaign campaign,
        CancellationToken ct) => StateOfAsync(campaign, true, ct);

    async ValueTask<Result<CampaignState>> StateOfAsync(PolicyDistributionCampaign campaign,
        bool withAppliedResults, CancellationToken ct)
    {
        try
        {
            var native = new PolicyCampaignReader(reader, events);
            var snapshot = await native.ReadAsync(campaign, ct).ConfigureAwait(false);
            var launch = snapshot.Launch!;
            var realm = campaign.Stream.Realm;
            var roster = await CampaignRoster.ReadAsync(content, snapshot, ct).ConfigureAwait(false);
            var teams = await content.ReadJsonAsync<IReadOnlyList<string>>(realm, launch.AudienceTeamsManifest, ct)
                .ConfigureAwait(false);
            var held = withAppliedResults
                ? snapshot.Admitted.Select(static admitted => admitted.Operation.AffectedOwner).ToHashSet()
                : [];
            var participants = new Dictionary<Uuid, PolicyCampaignParticipantSnapshot>();
            foreach (var member in roster.Order)
            {
                var stream = PolicyCampaignParticipant.StreamOf(campaign.TenantId, campaign.Id, member.PersonId);
                if (held.Contains(stream))
                    participants.Add(member.PersonId, await native.ReadParticipantAsync(campaign.TenantId, campaign.Id,
                        member.PersonId, ct: ct).ConfigureAwait(false));
            }

            var closingTotals = campaign.Closing is { } closed
                ? await content.ReadJsonAsync<CampaignTotalsView>(realm, closed.TotalsContent, ct).ConfigureAwait(false)
                : null;
            return Result<CampaignState>.Success(new CampaignState(snapshot, roster, teams, participants,
                closingTotals));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return Result<CampaignState>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The campaign content cannot be verified yet: {exception.Message}", true));
        }
    }
}
