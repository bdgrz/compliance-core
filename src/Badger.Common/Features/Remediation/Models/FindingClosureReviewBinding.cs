using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The exact proposal revision, reviewer and optional waiver accepted for final closure.</summary>
public sealed record FindingClosureReviewBinding(Uuid ClosureId, long ProposalRevision, Uuid ReviewerMemberId,
    ActorReference ReviewedBy, DateTimeOffset ReviewedAt, SeparationOfDutiesWaiverProof? Waiver);
