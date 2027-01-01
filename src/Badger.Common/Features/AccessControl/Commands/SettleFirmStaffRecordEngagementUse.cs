using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Settles the use of the staff record after the irreversible personal decision (irreversible decision) or after
///     cancellation (canceled). <see cref="Source" /> is the accepted admission fact; the receiver resolves the
///     terminal fact from the engagement owner and never infers one from missing native state.
/// </summary>
[Discriminator("bdgrz.firm-staff-record.settle-firm-staff-record-engagement-use", 1)]
public sealed record SettleFirmStaffRecordEngagementUse(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid SourceOwnerId,
    Uuid EngagementId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IEngagementPersonalDecisionUse, IEngagementPersonalDecisionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
