using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.TechnologyInventory.Events;

/// <summary>The name claim is held by the operational process record and change generation named by this fact.</summary>
[Discriminator("bdgrz.operational-process-name-claim.operational-process-name-claimed", 1)]
public sealed record OperationalProcessNameClaimed(EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordFact;
