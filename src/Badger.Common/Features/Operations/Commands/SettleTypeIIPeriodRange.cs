using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Settles exactly one reservation named by a period fact: an applied range becomes live and releases the range it
///     replaced, a close-frozen period releases its exact live range, and a cancellation or rejection releases only
///     the pending range. It never releases a newer reservation, and missing period state is transient.
/// </summary>
[Discriminator("bdgrz.type-ii-observation-calendar.settle-period-range", 1)]
public sealed record SettleTypeIIPeriodRange(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid PeriodId)
    : IRequest<ReceiverOutcome>, ITypeIIRangeReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
