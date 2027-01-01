using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.PolicyDistribution.Services;

/// <summary>
///     The audience of one campaign as replayed from its facts: the frozen launch audience and every attributed
///     amendment, each read from verified immutable content. People who left keep their place and their history.
/// </summary>
sealed class CampaignRoster
{
    readonly Dictionary<Uuid, CampaignParticipant> _participants = [];
    readonly List<CampaignParticipant> _order = [];
    readonly List<CampaignAmendmentView> _amendments = [];

    CampaignRoster()
    {
    }

    /// <summary>Everyone ever included, in inclusion order.</summary>
    public IReadOnlyList<CampaignParticipant> Order => _order;

    /// <summary>Every attributed amendment in order.</summary>
    public IReadOnlyList<CampaignAmendmentView> Amendments => _amendments;

    public CampaignParticipant? Find(Uuid personId) => _participants.GetValueOrDefault(personId);

    public CampaignParticipant? FindActive(Uuid personId) =>
        _participants.TryGetValue(personId, out var participant) && participant.IsActive ? participant : null;

    public static async Task<CampaignRoster> ReadAsync(IImmutableContentStore content,
        PolicyCampaignSnapshot campaign, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(campaign);
        var launch = campaign.Launch ?? throw new InvalidOperationException("The campaign was not launched.");
        var frozen = campaign.Frozen ?? throw new InvalidOperationException("The campaign audience was not frozen.");
        var realm = campaign.Stream.Realm;
        var roster = new CampaignRoster();
        var entries = await content.ReadJsonAsync<IReadOnlyList<CampaignAudienceEntry>>(realm,
            frozen.EntriesManifest, ct).ConfigureAwait(false);
        var frozenFact = NativeFactReference.Of(campaign.Stream, frozen);
        foreach (var entry in entries)
            roster.Add(new CampaignParticipant(entry.PersonId, entry.DisplayName, entry.WorkerType,
                entry.Department, true, "launch", launch.RosterSnapshotId, entry.DueOn, frozenFact));
        foreach (var change in campaign.Facts.Where(value => value is PolicyCampaignAudienceAmended or
            PolicyCampaignWorkforceAudienceAmended))
        {
            var workforce = change as PolicyCampaignWorkforceAudienceAmended;
            var snapshot = change as PolicyCampaignAudienceAmended;
            var amendments = workforce is not null ? new[] { workforce.Amendment } :
                await content.ReadJsonAsync<IReadOnlyList<CampaignAudienceAmendment>>(realm,
                    snapshot!.AmendmentsManifest, ct).ConfigureAwait(false);
            var fact = NativeFactReference.Of(campaign.Stream, change);
            var observationId = workforce?.WorkforceFact.EventId ?? snapshot!.RosterSnapshotId;
            foreach (var amendment in amendments)
            {
                roster._amendments.Add(new CampaignAmendmentView(workforce?.Reconciliation ?? snapshot!.Reconciliation,
                    amendment.PersonId, amendment.DisplayName, amendment.Reason, amendment.DueOn, observationId,
                    snapshot?.RosterContentSha256 ?? string.Empty, workforce?.Actor ?? snapshot!.Actor,
                    workforce?.AmendedAt ?? snapshot!.AmendedAt, workforce?.WorkforceFact));
                if (amendment.Reason is "joiner" or "mover_in")
                {
                    if (roster._participants.TryGetValue(amendment.PersonId, out var returning))
                    {
                        returning.RemovedReason = null;
                        returning.RemovedBy = null;
                        returning.Inclusion = amendment.Reason;
                        returning.IncludedBy = observationId;
                        returning.DueOn = amendment.DueOn!.Value;
                        returning.Department = amendment.Department;
                        returning.WorkerType = amendment.WorkerType!;
                        returning.IncludingFact = fact;
                    }
                    else
                        roster.Add(new CampaignParticipant(amendment.PersonId, amendment.DisplayName,
                            amendment.WorkerType!, amendment.Department, false, amendment.Reason,
                            observationId, amendment.DueOn!.Value, fact));
                }
                else if (roster._participants.TryGetValue(amendment.PersonId, out var leaving))
                {
                    leaving.RemovedReason = amendment.Reason;
                    leaving.RemovedBy = observationId;
                }
            }
        }

        return roster;
    }

    void Add(CampaignParticipant participant)
    {
        _participants.Add(participant.PersonId, participant);
        _order.Add(participant);
    }
}
