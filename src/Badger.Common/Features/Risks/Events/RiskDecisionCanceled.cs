using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Events;

/// <summary>
///     The pending residual assessment or acceptance was refused because a fact it relies on changed before it was
///     held. Nothing was assessed or accepted; <paramref name="Reason" /> is shown to the requester.
/// </summary>
[Discriminator("bdgrz.risk.decision.canceled", 1)]
public sealed record RiskDecisionCanceled(Uuid TenantId, Uuid ProgramId, Uuid RiskId, string Decision, string Reason,
    ImmutableContentRef Intent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
