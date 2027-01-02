using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Releases the risk's owner and reassessment triggers after the risk decision was recorded or canceled.
///     <paramref name="Source" /> is that terminal fact on the risk evaluation.
/// </summary>
[Discriminator("bdgrz.risk-governance.settle-decision-use", 1)]
public sealed record SettleRiskGovernanceDecisionUse(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid SourceOwnerId,
    Uuid ProgramId, Uuid RiskId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IRiskDecisionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
