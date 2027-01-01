using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Events;
using Badger.Features.Work.Commands;
namespace Badger.Features.Incidents.Models;

/// <summary>
///     The verified native completion of one follow-up work item: the work item and the proof of the committed
///     corrective-action completion that finished it.
/// </summary>
public sealed record ComplianceIncidentFollowUpCompletionView(
    Uuid WorkItemId,
    SourceFactProof<CorrectiveActionCompletedV2> Proof);
