using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Events;

/// <summary>
///     The root native acceptance of a period opening. The complete opening intent is persisted here before the
///     calendar is touched; the period only exists once <see cref="ObservationPeriodStarted" /> follows.
/// </summary>
[Discriminator("bdgrz.type-ii-period.type-ii-period-opening-accepted", 1)]
public sealed record TypeIIPeriodOpeningAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid ProgramId) : DomainEvent, INativeOperationFact;
