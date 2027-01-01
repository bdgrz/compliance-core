using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Contracts;

/// <summary>The exact bounded native identity shared by the four engagement transition kinds.</summary>
public interface IExaminationEngagementFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid SubjectId { get; }
    Uuid ProgramId { get; }
    long Revision { get; }
    string EngagementType { get; }
    Uuid BoundaryId { get; }
    Uuid? BaselineId { get; }
    long BaselineRevision { get; }
    ImmutableContentRef Change { get; }
    DateTimeOffset OccurredAt { get; }
    ImmutableContentRef? OperationResult { get; }
    Uuid ActorMemberId { get; }
}
