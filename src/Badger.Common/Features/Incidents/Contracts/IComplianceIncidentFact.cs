using Cntryl.Portia;
using Badger.Features.Incidents.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Incidents.Contracts;

public interface IComplianceIncidentFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid SubjectId { get; }
    long Revision { get; }
    Uuid? ActorMemberId { get; }
    ComplianceIncidentAuthorityHeader Header { get; }
    ImmutableContentRef CurrentContent { get; }
    ImmutableContentRef Change { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
    ImmutableContentRef OperationResult { get; }
    DateTimeOffset OccurredAt { get; }
}
