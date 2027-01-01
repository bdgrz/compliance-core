using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Work.Contracts;

/// <summary>A native accountability change; full original response/history lives in verified immutable content.</summary>
public interface IWorkAssignmentFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid ProgramId { get; }
    Uuid WorkItemId { get; }
    long Revision { get; }
    Uuid? AssigneeMemberId { get; }
    bool Escalated { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef? OperationResult { get; }
}
