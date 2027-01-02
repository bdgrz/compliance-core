using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Events;

/// <summary>
///     A residual assessment or an acceptance was admitted on the risk evaluation and waits until the owners of the
///     facts it relies on hold them. It advances no evaluation revision, but no other evaluation change is accepted
///     until it is recorded or canceled. <paramref name="Decision" /> is the kind of fact that will be recorded.
/// </summary>
[Discriminator("bdgrz.risk.decision.requested", 1)]
public sealed record RiskDecisionRequested(Uuid TenantId, Uuid ProgramId, Uuid RiskId, string Decision,
    ImmutableContentRef Intent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
