using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Holds the exact new range, and for an amendment the old range as well, on the program calendar. The calendar
///     refuses a range that overlaps another period's live range; the accepted opening or amendment is then
///     rejected. <paramref name="OperationId" /> and <paramref name="Generation" /> bind the reservation.
/// </summary>
[Discriminator("bdgrz.type-ii-observation-calendar.acquire-period-range", 1)]
public sealed record AcquireTypeIIPeriodRange(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid PeriodId,
    ObservationRange? OldRange, ObservationRange NewRange)
    : IRequest<ReceiverOutcome>, ITypeIIRangeReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
