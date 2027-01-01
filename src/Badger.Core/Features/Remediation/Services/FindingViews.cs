using System.Globalization;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Handlers;
namespace Badger.Features.Remediation.Services;

/// <summary>
///     Derives the status of a finding view from its parts and applies one accepted fact to a view, so the frozen
///     first response of a command is exactly the view the fact produces.
/// </summary>
static class FindingViews
{
    /// <summary>Recomputes status and readiness status at <paramref name="now" />.</summary>
    public static FindingView Settle(FindingView view, DateTimeOffset now)
    {
        var acceptances = view.Acceptances.Select(acceptance => acceptance with
        {
            State = acceptance.ExpiresAt > now ? "active" : "expired",
        }).ToArray();
        var remediated = view.CorrectiveActions.Count > 0 &&
                         view.CorrectiveActions.All(static action => action.Status is FindingStates.Completed or FindingStates.Cancelled);
        var status = view.Closure is not null ? FindingStates.Closed
            : view.ClosureProposal is not null ? FindingStates.Closing
            : remediated ? FindingStates.Remediated
            : FindingStates.Open;
        var readiness = view.Closure is not null ? FindingStates.Closed
            : remediated ? FindingStates.Remediated
            : acceptances.Any(static acceptance => acceptance.State == "active") ? FindingStates.Accepted
            : view.DueOn < DateOnly.FromDateTime(now.UtcDateTime) ? FindingStates.Overdue
            : FindingStates.Unresolved;
        return view with { Status = status, ReadinessStatus = readiness, Acceptances = acceptances };
    }

    public static FindingView WithRevision(FindingView view, FindingRevision revision, long number, DateTimeOffset now) =>
        Settle(view with
        {
            Revision = number,
            Severity = revision.Severity,
            OwnerMemberId = revision.OwnerMemberId,
            DueOn = revision.DueOn,
            AffectedScope = revision.AffectedScope,
            RootCause = revision.RootCause,
            History = [.. view.History, new FindingHistoryEntryView(number, "revised",
                $"Severity {revision.Severity}, owner {revision.OwnerMemberId}, due {Date(revision.DueOn)}: {revision.Reason}",
                revision.RevisedBy, revision.RevisedAt)],
        }, now);

    public static FindingView WithAnalysis(FindingView view, string analysis, string severity, IReadOnlyList<FindingLink> affectedRecords,
        long number, ActorReference actor, DateTimeOffset at) => Settle(view with
        {
            Revision = number,
            Analysis = analysis,
            Severity = severity,
            AffectedRecords = affectedRecords.ToArray(),
            History = [.. view.History, new FindingHistoryEntryView(number, "analysis_revised", analysis, actor, at)],
        }, at);

    public static FindingView WithAcceptance(FindingView view, FindingAcceptanceView acceptance, long number,
        DateTimeOffset now) =>
        Settle(view with
        {
            Revision = number,
            Acceptances = [.. view.Acceptances, acceptance],
            History = [.. view.History, new FindingHistoryEntryView(number, "acceptance_linked",
                $"{acceptance.Kind} {acceptance.RecordId} until {acceptance.ExpiresAt:O}", acceptance.LinkedBy,
                acceptance.LinkedAt)],
        }, now);

    public static FindingView WithClosure(FindingView view, FindingClosureView closure, long number, DateTimeOffset now) =>
        Settle(view with
        {
            Revision = number,
            Closure = closure,
            ClosureProposal = null,
            History = [.. view.History, new FindingHistoryEntryView(number, "closed",
                $"Decision {closure.DecisionId}: {closure.Rationale}", closure.ClosedBy, closure.ClosedAt)],
        }, now);

    public static FindingView WithReopen(FindingView view, string reason, long number,
        ActorReference actor, DateTimeOffset at, DateTimeOffset now) =>
        Settle(view with
        {
            Revision = number,
            Closure = null,
            ClosureProposal = null,
            History = [.. view.History, new FindingHistoryEntryView(number, "reopened", reason, actor, at)],
        }, now);

    public static FindingView WithCompletedAction(FindingView view, CorrectiveActionView action, DateTimeOffset now) =>
        Settle(view with
        {
            CorrectiveActions = view.CorrectiveActions.Select(item => item.ActionId == action.ActionId ? action : item)
                .ToArray(),
            History = [.. view.History, new FindingHistoryEntryView(action.Revision, "corrective_action_completed",
                action.ResolutionNotes!, action.CompletedBy!, action.CompletedAt!.Value)],
        }, now);

    public static FindingView WithProposal(FindingView view, FindingClosureProposalView proposal, long number, DateTimeOffset now) =>
        Settle(view with
        {
            Revision = number,
            ClosureProposal = proposal,
            History = [.. view.History, new FindingHistoryEntryView(number, "closure_proposed",
                $"Closure {proposal.ClosureId}: {proposal.Terms.Rationale}", proposal.ProposedBy, proposal.ProposedAt)],
        }, now);

    public static FindingView WithReturnedProposal(FindingView view, string comments, long number,
        ActorReference reviewer, DateTimeOffset reviewedAt) => Settle(view with
        {
            Revision = number,
            ClosureProposal = null,
            History = [.. view.History, new FindingHistoryEntryView(number, "closure_returned", comments, reviewer, reviewedAt)],
        }, reviewedAt);

    public static FindingView WithWithdrawnProposal(FindingView view, long number, ActorReference proposer, DateTimeOffset withdrawnAt) =>
        Settle(view with
        {
            Revision = number,
            ClosureProposal = null,
            History = [.. view.History, new FindingHistoryEntryView(number, "closure_withdrawn",
                $"Closure {view.ClosureProposal!.ClosureId} withdrawn.", proposer, withdrawnAt)],
        }, withdrawnAt);

    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static FindingView WithCancelledAction(FindingView view, CorrectiveActionView action, DateTimeOffset now) =>
        Settle(view with
        {
            CorrectiveActions = view.CorrectiveActions.Select(item => item.ActionId == action.ActionId ? action : item)
                .ToArray(),
            History = [.. view.History, new FindingHistoryEntryView(action.Revision, "corrective_action_cancelled",
                action.CancellationReason!, action.CancelledBy!, action.CancelledAt!.Value)],
        }, now);

    public static FindingView WithChangedAction(FindingView view, CorrectiveActionView action,
        ActorReference actor, DateTimeOffset now) => Settle(view with
        {
            CorrectiveActions = view.CorrectiveActions.Select(item => item.ActionId == action.ActionId ? action : item)
                .ToArray(),
            History = [.. view.History, new FindingHistoryEntryView(action.Revision, "corrective_action_changed",
                $"Action {action.ActionId}: owner {action.OwnerMemberId}, due {Date(action.DueOn)}: {action.Description}", actor, now)],
        }, now);
}
