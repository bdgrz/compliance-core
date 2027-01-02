using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Contracts;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Records the pending residual assessment or acceptance once every fact it relies on is held by its owner.
///     <paramref name="Source" /> is the admitted request on the risk evaluation.
/// </summary>
[Discriminator("bdgrz.risk.decision.complete", 1)]
public sealed record CompleteRiskDecision(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, ImmutableContentRef Intent, Uuid RiskId)
    : IRequest<ReceiverOutcome>, IIdentifiedRequest, IRiskDecisionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
