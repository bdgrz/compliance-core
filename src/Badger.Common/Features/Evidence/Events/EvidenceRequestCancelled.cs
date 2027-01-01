using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evidence.Events;

/// <summary>Cancels an open request with an attributed rationale; cancellation is final.</summary>
[Discriminator("bdgrz.evidence.request.cancelled", 2)]
public sealed record EvidenceRequestCancelled(Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId,
    long Revision, string Rationale, ActorReference CancelledBy, DateTimeOffset CancelledAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
