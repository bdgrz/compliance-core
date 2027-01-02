using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Contracts;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Refuses the pending residual assessment or acceptance because a fact it relies on changed before its owner held
///     it. A decision that is already recorded is never canceled.
/// </summary>
[Discriminator("bdgrz.risk.decision.cancel", 1)]
public sealed record CancelRiskDecision(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, ImmutableContentRef Intent, Uuid RiskId, string Reason)
    : IRequest<ReceiverOutcome>, IIdentifiedRequest, IRiskDecisionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
