using Cntryl.Portia;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Materializes one admitted comment as its own thread. <paramref name="Source" /> is the
///     <see cref="AuditorCommentAdmitted" /> fact on the request and <paramref name="Intent" /> its frozen
///     <c>ChildAdmissionIntent</c>; the receiver verifies both on the authoritative request.
/// </summary>
[Discriminator("bdgrz.auditor-comment.materialize", 1)]
public sealed record MaterializeAuditorComment(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RequestId,
    Uuid CommentId)
    : IRequest<ReceiverOutcome>, IAuditorRequestReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
