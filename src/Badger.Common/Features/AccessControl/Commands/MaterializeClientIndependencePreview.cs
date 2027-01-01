using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Computes the historical preview from the frozen intent of an admitted evaluation and records it on the
///     decision owner of that evaluation. It reads only the frozen snapshot, never a live source, and the preview
///     always stays blocked from production acceptance.
/// </summary>
[Discriminator("bdgrz.client-independence-decision.materialize-preview", 1)]
public sealed record MaterializeClientIndependencePreview(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid EvaluationId)
    : IRequest<ReceiverOutcome>, IClientIndependencePreviewReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
