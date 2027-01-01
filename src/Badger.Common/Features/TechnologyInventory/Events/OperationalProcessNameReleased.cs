using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.TechnologyInventory.Events;

/// <summary>The name claim was released by the operational process record and change generation that held it.</summary>
[Discriminator("bdgrz.operational-process-name-claim.operational-process-name-released", 1)]
public sealed record OperationalProcessNameReleased(EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordFact;
