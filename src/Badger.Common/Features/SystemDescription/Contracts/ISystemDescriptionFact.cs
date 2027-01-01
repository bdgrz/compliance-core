using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Models;
namespace Badger.Features.SystemDescription.Contracts;

public interface ISystemDescriptionFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid ProgramId { get; }
    Uuid SystemDescriptionId { get; }
    long AggregateRevision { get; }
    DateTimeOffset OccurredAt { get; }
    SystemDescriptionAuthorityHeader Header { get; }
    ImmutableContentRef CurrentVersionContent { get; }
    ImmutableContentRef CurrentAuthorityContent { get; }
    ImmutableContentRef? SourceSnapshotContent { get; }
    ImmutableContentRef? OperationResult { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
    Uuid ActorMemberId { get; }
}
