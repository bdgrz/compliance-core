using Cntryl.Portia;
using Badger.Features.Evidence.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Evidence.Commands;

/// <summary>
///     Holds one fulfilled evidence request for a risk action completion review. <paramref name="SourceContentEventId" />
///     and <paramref name="SourceRevision" /> name the fulfilment fact the review pinned; the receiver refuses
///     and fences when the request is no longer exactly that. <paramref name="ReceivingOwnerId" /> is the action under
///     review.
/// </summary>
[Discriminator("bdgrz.evidence-request.authorize-action-completion-use", 1)]
public sealed record AuthorizeEvidenceRequestActionCompletionUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid SourceContentEventId, ulong SourceRevision, Uuid ReceivingOwnerId,
    Uuid ProgramId)
    : ISourceUseAuthorization, IEvidenceRequestReceiver
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ulong ExpectedContentRevision => SourceRevision;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
