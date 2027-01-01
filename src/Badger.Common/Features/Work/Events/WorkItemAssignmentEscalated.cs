using Cntryl.Portia;
using Badger.Features.Work.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

/// <summary>Compact current accountability plus exact original native operation and immutable change/result.</summary>
[Discriminator("bdgrz.work.escalated", 2)]
public sealed record WorkItemAssignmentEscalated(Uuid TenantId, Uuid ProgramId, Uuid WorkItemId,
    long Revision, Uuid? AssigneeMemberId, bool Escalated, ImmutableContentRef Change,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, IWorkAssignmentFact;
