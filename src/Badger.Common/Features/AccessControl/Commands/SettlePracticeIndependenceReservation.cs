using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Settles the temporary reservation of one practice subject after the operation recorded its terminal fact or was
///     rejected. A settlement before any reservation fences the key against late acquisition. It never removes a
///     permanent commitment.
/// </summary>
[Discriminator("bdgrz.practice-independence-commitment.settle-practice-independence-reservation", 1)]
public sealed record SettlePracticeIndependenceReservation(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    PracticeSubjectKind SubjectKind, Uuid SubjectId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IEngagementAcceptanceReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;

    Uuid ISourceUseSettlement.SourceOwnerId => SubjectId;
}
