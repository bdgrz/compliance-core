using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Operations.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Services;

static class FindingClosureWork
{
    public const string Kind = "finding_closure_review";

    public static WorkCandidate? Candidate(FindingClosureWorkState finding)
    {
        if (finding.Closed || finding.Proposal is not { } proposal ||
            finding.Actions.Any(static action => action.Status is not (FindingStates.Completed or FindingStates.Cancelled)))
            return null;
        var excluded = proposal.Authors.ToHashSet();
        excluded.Add(finding.OwnerMemberId);
        foreach (var action in finding.Actions)
        {
            excluded.Add(action.OwnerMemberId);
            if (action.CompletedByMemberId is { } completedBy)
                excluded.Add(completedBy);
            if (action.CancelledByMemberId is { } cancelledBy)
                excluded.Add(cancelledBy);
        }
        var identity = Uuid.CreateVersion5(finding.FindingId,
            $"finding-closure-review\n{proposal.ClosureId}\n{proposal.Revision.ToString(CultureInfo.InvariantCulture)}");
        return new WorkCandidate(WorkCandidate.IdFor(identity, Kind), Kind, finding.FindingId,
            null, finding.FindingId, $"Review finding closure: {finding.Title}",
            $"Closure proposal revision {proposal.Revision} awaits independent Compliance Lead review.",
            finding.DueOn, FindingStates.Materiality(finding.Severity), "review",
            $"/api/v1/findings/{finding.FindingId}/closure-proposals/{proposal.ClosureId}/revisions/{proposal.Revision}/reviews",
            new OperatingHolder(OperatingAuthority.ProgramManagerHolder, finding.ProgramId),
            null, excluded, proposal.ProposedAt);
    }

    public static WorkCandidate? Candidate(FindingView finding) => Candidate(new FindingClosureWorkState(
        finding.TenantId, finding.ProgramId, finding.FindingId, finding.Revision, finding.Title,
        finding.Severity, finding.OwnerMemberId, finding.DueOn,
        finding.CorrectiveActions.Select(static action => new FindingClosureActionState(action.ActionId,
            action.OwnerMemberId, action.Status, action.CompletedByMemberId, action.CancelledByMemberId,
            action.CancellationReason)).ToArray(),
        finding.Closure is not null, finding.History.Max(static entry => entry.At), Proposal(finding)));

    internal static FindingClosureProposalWorkState? Proposal(FindingView finding) =>
        finding.ClosureProposal is not { } proposal ? null :
            new FindingClosureProposalWorkState(proposal.ClosureId, proposal.ProposalRevision,
                proposal.Authors ?? [Uuid.Parse(proposal.ProposedBy.Id, CultureInfo.InvariantCulture)], proposal.ProposedAt);
}
