using Cntryl.Portia;
using Badger.Features.Risks.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Appends <see cref="RiskTreatmentActionCompletionReviewed" /> once every cited evidence request is held.
///     <paramref name="EvidenceUseProofs" /> is the complete manifest of the held evidence fulfilments; the receiver
///     re-derives it from the authoritative evidence requests and refuses any difference. A review canceled or
///     superseded is a terminal no-op.
/// </summary>
[Discriminator("bdgrz.risk-treatment-action.complete-review", 1)]
public sealed record CompleteRiskTreatmentActionReview(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid ActionId, ImmutableContentRef EvidenceUseProofs)
    : IRequest<ReceiverOutcome>, IRiskActionReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
