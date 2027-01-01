using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.TechnologyInventory.Events;

/// <summary>The pending operational process change was canceled after a definite failure; it fences the local apply before any newly acquired claim is released.</summary>
[Discriminator("bdgrz.operational-process.operational-process-change-canceled", 1)]
public sealed record OperationalProcessChangeCanceled(EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordFact;
