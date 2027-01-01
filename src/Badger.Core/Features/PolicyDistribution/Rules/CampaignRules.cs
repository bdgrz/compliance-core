using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Models;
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
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Rules;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Rules;

/// <summary>
///     The business rules of a campaign: what a launch freezes, how a reconciliation amends the audience, and what
///     each participant result must satisfy before the campaign admits it. Every rule judges the campaign's own facts
///     and the admitted results at the revision the caller expected, never a projection.
/// </summary>
static class CampaignRules
{
    public const int MaximumInstructions = 4000;

    public static CommandFailure? CheckLaunch(DateOnly dueOn, DateOnly launchedOn, string? instructions)
    {
        if (dueOn < launchedOn)
            return CommandFailure.InvalidContent("A campaign due date cannot be before its launch.");
        return instructions?.Length > MaximumInstructions
            ? CommandFailure.InvalidContent("Campaign instructions must be at most 4000 characters.")
            : null;
    }

    /// <summary>The frozen launch audience, one entry per matching person in canonical person order.</summary>
    public static IReadOnlyList<CampaignAudienceEntry> Entries(RosterAudience audience, DateOnly dueOn)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Matching.Values
            .OrderBy(static match => match.PersonId.ToString(), StringComparer.Ordinal)
            .Select(match => new CampaignAudienceEntry(match.PersonId, match.DisplayName, match.WorkerType,
                match.Department, match.StartDate, Max(dueOn, match.StartDate.AddDays(
                    PolicyDistributionCampaign.JoinerDays))))
            .ToArray();
    }

    /// <summary>
    ///     The attributed amendments of a reconciliation: removed people keep their history, additions are joiners
    ///     or movers with a due date. The frozen launch audience is never edited.
    /// </summary>
    public static IReadOnlyList<CampaignAudienceAmendment> Amendments(CampaignRoster roster, RosterAudience current,
        IReadOnlySet<Uuid> previouslyPresent, DateOnly launchDueOn, DateOnly observedOn)
    {
        var amendments = new List<CampaignAudienceAmendment>();
        foreach (var participant in roster.Order.Where(static participant => participant.IsActive))
            if (!current.Matching.ContainsKey(participant.PersonId))
                amendments.Add(new CampaignAudienceAmendment(participant.PersonId, participant.DisplayName,
                    current.Present.Contains(participant.PersonId) ? "mover_out" : "leaver", null, null, null));
        foreach (var match in current.Matching.Values.OrderBy(static match => match.PersonId.ToString(),
                     StringComparer.Ordinal))
        {
            if (roster.FindActive(match.PersonId) is not null)
                continue;
            var joiner = !previouslyPresent.Contains(match.PersonId);
            amendments.Add(new CampaignAudienceAmendment(match.PersonId, match.DisplayName,
                joiner ? "joiner" : "mover_in", match.WorkerType, match.Department,
                joiner
                    ? match.StartDate.AddDays(PolicyDistributionCampaign.JoinerDays)
                    : launchDueOn));
        }

        return amendments;
    }

    /// <summary>The checks every participant result shares: an open campaign and a currently included person.</summary>
    public static CommandFailure? CheckOpen(PolicyCampaignSnapshot campaign)
    {
        if (!campaign.IsLaunched)
            return CommandFailure.MissingRecord("The campaign was not found.");
        if (campaign.IsClosed)
            return CommandFailure.StateConflict("The campaign is closed.");
        return campaign.IsSealed
            ? CommandFailure.StateConflict("The campaign is closing; its result admission is sealed.")
            : null;
    }

    public static CommandFailure? CheckAcknowledgement(CampaignState state, AcknowledgePolicy request)
    {
        var campaign = state.Campaign;
        if (CheckOpen(campaign) is { } failure)
            return failure;
        var subject = campaign.Subject!;
        if (subject.Kind != "policy")
            return CommandFailure.StateConflict("A training campaign records completions, not acknowledgements.");
        if (state.Roster.FindActive(request.PersonId) is null)
            return CommandFailure.MissingRecord("The person is not in this campaign's current audience.");
        if (request.PolicyVersion != subject.Version ||
            !StringComparer.Ordinal.Equals(request.ContentSha256, subject.ContentSha256))
            return CommandFailure.StateConflict(
                "The acknowledgement must name this campaign's exact policy version and content hash.");
        if (!StringComparer.Ordinal.Equals(request.AcknowledgementText, campaign.Launch!.AcknowledgementText))
            return CommandFailure.InvalidContent("The acknowledgement must store the exact acknowledgement text shown.");
        return Admitted(state, request.PersonId, CampaignParticipantResultKind.PolicyAcknowledgement).Any()
            ? CommandFailure.StateConflict("The person already acknowledged this campaign.")
            : null;
    }

    public static CommandFailure? CheckCompletion(CampaignState state, RecordTrainingCompletion request,
        DateTimeOffset now)
    {
        var campaign = state.Campaign;
        if (CheckOpen(campaign) is { } failure)
            return failure;
        var subject = campaign.Subject!;
        if (subject.Kind != "training")
            return CommandFailure.StateConflict("A policy campaign records acknowledgements, not completions.");
        if (state.Roster.FindActive(request.PersonId) is null)
            return CommandFailure.MissingRecord("The person is not in this campaign's current audience.");
        if (request.RequirementVersion != subject.Version)
            return CommandFailure.StateConflict(
                "The completion must name this campaign's exact training requirement version.");
        if (request.Source is not ("manual" or "lms_export") ||
            string.IsNullOrWhiteSpace(request.EvidenceReference) || request.EvidenceReference.Length > 1024)
            return CommandFailure.InvalidContent(
                "A completion requires a manual or lms_export source and an evidence reference of at most 1024 characters.");
        if (request.CompletedOn > DateOnly.FromDateTime(now.UtcDateTime))
            return CommandFailure.InvalidContent("A completion cannot be dated in the future.");
        return Admitted(state, request.PersonId, CampaignParticipantResultKind.TrainingCompletion).Any()
            ? CommandFailure.StateConflict("A completion is already recorded for this person.")
            : null;
    }

    public static async ValueTask<CommandFailure?> CheckWaiverAsync(IImmutableContentStore content, CampaignState state,
        ApproveCampaignWaiver request, DateTimeOffset now, CancellationToken ct)
    {
        var campaign = state.Campaign;
        if (CheckOpen(campaign) is { } failure)
            return failure;
        if (state.Roster.FindActive(request.PersonId) is null)
            return CommandFailure.MissingRecord("The person is not in this campaign's current audience.");
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (Admitted(state, request.PersonId, CampaignParticipantResultKind.Waiver).LastOrDefault() is { } last)
        {
            var prior = await CampaignAdmissions.ReadAuthoredAsync<ApproveCampaignWaiver>(content,
                campaign.TenantId, last, ct).ConfigureAwait(false);
            if (prior.ExpiresOn > today)
                return CommandFailure.StateConflict("The person already has an active exception.");
        }

        if (Admitted(state, request.PersonId, CampaignParticipantResultKind.PolicyAcknowledgement).Any() ||
            Admitted(state, request.PersonId, CampaignParticipantResultKind.TrainingCompletion).Any())
            return CommandFailure.StateConflict("A satisfied person needs no exception.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 4000)
            return CommandFailure.InvalidContent("An exception requires a reason of at most 4000 characters.");
        return request.ExpiresOn <= today || request.ExpiresOn > today.AddMonths(12)
            ? CommandFailure.InvalidContent("An exception must expire within 12 months.")
            : null;
    }

    public static CommandFailure? CheckClosure(CampaignState state, CloseCampaign request, DateOnly asOf)
    {
        if (CheckOpen(state.Campaign) is { } failure)
            return failure;
        if (string.IsNullOrWhiteSpace(request.Rationale) || request.Rationale.Length > 4000)
            return CommandFailure.InvalidContent("Closing a campaign requires a rationale of at most 4000 characters.");
        return state.Totals(asOf).Pending > 0
            ? CommandFailure.StateConflict("A campaign cannot close while a participant is pending within their due date.")
            : null;
    }

    /// <summary>The results of one kind that the campaign admitted for a person, in admission order.</summary>
    public static IEnumerable<PolicyParticipantResultAdmitted> Admitted(CampaignState state, Uuid personId,
        CampaignParticipantResultKind kind) =>
        state.Campaign.AdmittedFor(PolicyCampaignParticipant.StreamOf(state.Campaign.TenantId, state.Campaign.Id,
                personId))
            .Where(admitted => PolicyDistributionCampaign.KindOf(admitted) == kind);

    static DateOnly Max(DateOnly left, DateOnly right) => left > right ? left : right;
}
