using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>The proposer withdrew this exact proposal revision, fencing any accepted but unclosed review.</summary>
[Discriminator("bdgrz.finding.closure.withdrawn", 1)]
public sealed record FindingClosureWithdrawn(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, Uuid ClosureId, long ProposalRevision, ActorReference WithdrawnBy, DateTimeOffset WithdrawnAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult,
    FindingClosureReviewCancellation? CanceledReview = null)
    : DomainEvent, INativeOperationFact;
