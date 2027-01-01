using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Events;

/// <summary>
///     The calendar holds the new range of one opening or amendment. The calendar's own reservation generation is the
///     number of authorizations up to and including this fact. <paramref name="PriorOperationId" /> names the live
///     reservation an amendment replaces; that reservation stays held until the amendment is applied. The range and
///     period remain on the native fact; Header and CurrentAuthority bind the compact live authority and linked terminal history.
/// </summary>
[Discriminator("bdgrz.type-ii-observation-calendar.type-ii-period-range-authorized", 2)]
public sealed record TypeIIPeriodRangeAuthorized(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid PeriodId,
    TypeIIRangeOperationKind Kind, ObservationRange NewRange, Uuid? PriorOperationId,
    TypeIIObservationCalendarHeader Header, ImmutableContentRef CurrentAuthority)
    : DomainEvent, INativeOperationFact;
