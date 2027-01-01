using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Readiness.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Holds one exact gap plan for a readiness decision. <paramref name="SourceContentEventId" /> and
///     <paramref name="SourceRevision" /> are the plan fact and plan revision the decision froze at admission;
///     an absent plan is the empty event at revision zero. The receiver refuses and fences when the gap plan is no
///     longer exactly that, so a changed plan fences the decision instead of being silently adopted.
///     <paramref name="ReceivingOwnerId" /> is the program the decision belongs to.
/// </summary>
[Discriminator("bdgrz.readiness-gap-plan.authorize-readiness-decision-use", 1)]
public sealed record AuthorizeReadinessGapPlanReadinessDecisionUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid SourceContentEventId, ulong SourceRevision, Uuid ReceivingOwnerId)
    : ISourceUseAuthorization, IReadinessReceiver
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ulong ExpectedContentRevision => SourceRevision;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
