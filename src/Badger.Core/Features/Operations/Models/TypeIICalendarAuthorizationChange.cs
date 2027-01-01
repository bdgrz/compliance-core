using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

public sealed record TypeIICalendarAuthorizationChange(OperationProvenance Operation, ImmutableContentRef Intent,
    Uuid PeriodId, TypeIIRangeOperationKind Kind, ObservationRange NewRange, Uuid? PriorOperationId);
