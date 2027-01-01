using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>Open corrective work was cancelled with its reason, actor and time preserved.</summary>
[Discriminator("bdgrz.finding.corrective_action.cancelled", 1)]
public sealed record CorrectiveActionCancelled(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, Uuid ActionId, string Reason, Uuid CancelledByMemberId, ActorReference CancelledBy,
    DateTimeOffset CancelledAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
