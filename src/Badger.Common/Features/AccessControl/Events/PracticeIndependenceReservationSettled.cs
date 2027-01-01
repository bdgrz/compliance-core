using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The temporary reservation of a practice subject ended after the operation recorded its terminal fact. A
///     settlement before any reservation fences the key against late acquisition. A permanent commitment made by the
///     operation is never removed by its settlement.
/// </summary>
[Discriminator("bdgrz.practice-independence-commitment.practice-independence-reservation-settled", 1)]
public sealed record PracticeIndependenceReservationSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, ISourceUseFact;
