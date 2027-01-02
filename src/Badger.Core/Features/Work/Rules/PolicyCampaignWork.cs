using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Work.Rules;

/// <summary>
///     Turns an open policy or training campaign's unsatisfied people into work (M0-D15, M0-D12). A person with a
///     platform membership acknowledges personally. Campaign owners with current program-management authority
///     record training evidence and acknowledgements for people without platform membership.
/// </summary>
static class PolicyCampaignWork
{
    public const string Acknowledgement = "policy_acknowledgement";
    public const string TrainingCompletion = "training_completion";

    public static IReadOnlyCollection<string> ProjectedKinds => [Acknowledgement, TrainingCompletion];

    public static bool RequiresProgramManagement(WorkCandidate candidate) =>
        candidate.Kind == TrainingCompletion ||
        candidate.Kind == Acknowledgement && candidate.NextAction == "record_acknowledgement";

    public static bool IsFullyProjected(IReadOnlySet<string> projectedKinds) =>
        ProjectedKinds.All(projectedKinds.Contains);

    /// <summary>
    ///     Loads work for the program's open campaigns. The directory only enumerates campaign identities; each
    ///     campaign and each person's membership link are read from their source ledgers.
    /// </summary>
    internal static async ValueTask<Result<IReadOnlyList<WorkCandidate>>> LoadAsync(
        IAggregateReader reader, CampaignSource campaignSource, ICampaignDirectoryReader directory,
        CampaignDirectoryReadConsistency consistency, Uuid tenantId, Uuid programId,
        DateOnly today, CancellationToken ct)
    {
        var fence = await consistency.CaptureAsync(tenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<IReadOnlyList<WorkCandidate>>.Failure(fence.Error);

        var candidates = new List<WorkCandidate>();
        var members = new Dictionary<Uuid, IReadOnlyList<Uuid>>();
        var people = new Dictionary<Uuid, PolicyAcknowledgementPersonSnapshot>();
        var resolved = new HashSet<Uuid>();
        string? cursor = null;
        do
        {
            var page = await directory.ListProgramAsync(tenantId, programId, 200, cursor, ct).ConfigureAwait(false);
            foreach (var summary in page.Items.Where(summary => summary.TenantId == tenantId &&
                                                               summary.ProgramId == programId &&
                                                               summary.Status == "open"))
            {
                var loaded = await campaignSource.ReadAsync(tenantId, programId, summary.CampaignId, ct)
                    .ConfigureAwait(false);
                if (!loaded.IsSuccess)
                {
                    if (loaded.Error.Kind == RequestErrorKind.NotFound)
                        continue;
                    return Result<IReadOnlyList<WorkCandidate>>.Failure(loaded.Error);
                }

                var campaign = loaded.Value;
                foreach (var person in campaign.ParticipantViews(today, null)
                             .Where(person => person.State is "pending" or "overdue" && resolved.Add(person.PersonId)))
                {
                    var record = await reader.HydrateAsync(new Person(tenantId, person.PersonId), ct)
                        .ConfigureAwait(false);
                    people[person.PersonId] = PolicyAcknowledgementPersonSnapshot.Capture(record);
                    members[person.PersonId] = record.LinkedMemberIds;
                }
                candidates.AddRange(Candidates(campaign, today, members, people));
            }
            cursor = page.NextCursor;
        } while (cursor is not null);

        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(tenantId,
            fence.Value, ct).ConfigureAwait(false);
        return confirmed.IsSuccess
            ? Result<IReadOnlyList<WorkCandidate>>.Success(candidates)
            : Result<IReadOnlyList<WorkCandidate>>.Failure(confirmed.Error);
    }

    internal static IReadOnlyList<WorkCandidate> Candidates(CampaignState state, DateOnly today,
        IReadOnlyDictionary<Uuid, IReadOnlyList<Uuid>> membersByPerson,
        IReadOnlyDictionary<Uuid, PolicyAcknowledgementPersonSnapshot>? people = null)
    {
        var campaign = state.Campaign;
        if (!campaign.IsLaunched || campaign.IsSealed || campaign.Subject is not { } subject)
            return [];
        var candidates = new List<WorkCandidate>();
        foreach (var person in state.ParticipantViews(today, null)
                     .Where(static person => person.State is "pending" or "overdue"))
        {
            candidates.Add(CreateCandidate(campaign.ProgramId, campaign.Id,
                subject, campaign.OwnerMemberId, campaign.LaunchedAt, person.PersonId,
                person.DisplayName, person.DueOn, membersByPerson.GetValueOrDefault(person.PersonId, [])) with
            {
                AcknowledgementPerson = people is not null && people.TryGetValue(person.PersonId, out var captured)
                    ? captured : null,
            });
        }
        return candidates;
    }

    public static WorkCandidate CreateCandidate(Uuid programId, Uuid campaignId,
        CampaignSubject subject, Uuid ownerMemberId, DateTimeOffset launchedAt, Uuid personId,
        string displayName, DateOnly dueOn, IReadOnlyList<Uuid> memberIds)
    {
        var training = subject.Kind == "training";
        var kind = training ? TrainingCompletion : Acknowledgement;
        var sourceId = Uuid.CreateVersion5(campaignId, "participant:" + personId);
        var path = $"/v1/campaigns/{campaignId}/" +
                   (training ? "completions" : "acknowledgements");
        var label = $"{subject.Identifier} v{subject.Version} {subject.Title}";
        var owner = new OperatingHolder(OperatingAuthority.MemberHolder, ownerMemberId);
        if (training)
            return new WorkCandidate(WorkCandidate.IdFor(sourceId, kind), kind, sourceId, null, null,
                $"Record {label} completion for {displayName}",
                $"{displayName}'s training completion requires reviewed manual or LMS-export evidence.",
                dueOn, null, "record_completion", path, owner,
                new OperatingHolder(OperatingAuthority.ProgramRecorderHolder, programId),
                new HashSet<Uuid>(), launchedAt);
        // Only the person may acknowledge once any member is linked. With several links no member is chosen, and the
        // recorder guard keeps everyone else from being assigned.
        return memberIds is [var member]
            ? new WorkCandidate(WorkCandidate.IdFor(sourceId, kind), kind, sourceId, null, null,
                $"Acknowledge {label}", "You are in this policy campaign's audience.",
                dueOn, null, "acknowledge", path,
                new OperatingHolder(OperatingAuthority.MemberHolder, member), null,
                new HashSet<Uuid>(), launchedAt)
            : new WorkCandidate(WorkCandidate.IdFor(sourceId, kind), kind, sourceId, null, null,
                $"Collect {label} acknowledgement from {displayName}",
                memberIds.Count == 0
                    ? $"{displayName} has no platform membership, so the campaign owner records the result."
                    : $"{displayName} is linked to several members and must acknowledge personally through any of them.",
                dueOn, null, "record_acknowledgement", path, owner,
                new OperatingHolder(OperatingAuthority.ProgramRecorderHolder, programId),
                new HashSet<Uuid>(), launchedAt);
    }
}
