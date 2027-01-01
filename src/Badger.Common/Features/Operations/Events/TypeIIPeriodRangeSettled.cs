using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Events;

/// <summary>
///     The calendar settled exactly one reservation, <paramref name="TargetOperationId" />, and for an applied
///     amendment also released the replaced <paramref name="ReleasedOperationId" />. A settlement before any
///     authorization fences the reservation so a late acquisition is refused.
/// </summary>
[Discriminator("bdgrz.type-ii-observation-calendar.type-ii-period-range-settled", 2)]
public sealed record TypeIIPeriodRangeSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid PeriodId,
    TypeIIRangeSettlementKind Settlement, Uuid TargetOperationId, Uuid? ReleasedOperationId,
    TypeIIObservationCalendarHeader Header, ImmutableContentRef CurrentAuthority)
    : DomainEvent, INativeOperationFact;
