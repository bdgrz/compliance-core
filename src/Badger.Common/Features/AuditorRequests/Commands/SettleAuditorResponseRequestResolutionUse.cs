using Cntryl.Portia;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Settles the resolution use of one response. <paramref name="Source" /> is the terminal request fact: the
///     resolution for <see cref="SourceUseSettlementDisposition.ParentClosed" />, the cancellation for
///     <see cref="SourceUseSettlementDisposition.Canceled" />. A settlement before any grant fences the key so a delayed
///     acquisition cannot recreate the authority.
/// </summary>
[Discriminator("bdgrz.auditor-response.settle-request-resolution-use", 1)]
public sealed record SettleAuditorResponseRequestResolutionUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid ReceivingOwnerId, Uuid ProgramId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IAuditorRequestReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
