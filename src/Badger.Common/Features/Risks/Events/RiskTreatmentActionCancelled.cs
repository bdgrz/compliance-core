using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Risks.Events;

/// <summary>Unfinished treatment work was canceled while its history is retained.</summary>
[Discriminator("bdgrz.risk.treatment_action.cancelled", 2)]
public sealed record RiskTreatmentActionCancelled(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    Uuid ActionId, Uuid CancellationId, string Rationale, ActorReference CancelledBy, DateTimeOffset CancelledAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
