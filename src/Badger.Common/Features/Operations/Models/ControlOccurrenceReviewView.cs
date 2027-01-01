using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The independent review decision on one exact attestation version: approved, returned,
///     action_requested, or deferred. Requested actions become findings.
/// </summary>
public sealed record ControlOccurrenceReviewView(Uuid DecisionId, Uuid AttestationId,
    int AttestationVersion, string Outcome, string Rationale,
    IReadOnlyList<string> RequestedActions, Uuid ReviewerMemberId, ActorReference ReviewedBy,
    DateTimeOffset ReviewedAt, Uuid? SeparationOfDutiesWaiverId = null,
    string? FindingDecision = null, string? FindingRationale = null);
