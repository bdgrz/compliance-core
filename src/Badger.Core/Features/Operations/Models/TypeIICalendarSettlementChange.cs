using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

public sealed record TypeIICalendarSettlementChange(OperationProvenance Operation, ImmutableContentRef Intent,
    Uuid PeriodId, TypeIIRangeSettlementKind Settlement, Uuid TargetOperationId, Uuid? ReleasedOperationId);
