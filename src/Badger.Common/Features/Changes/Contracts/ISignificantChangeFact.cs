using Cntryl.Portia;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Changes.Contracts;

public interface ISignificantChangeFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid SubjectId { get; }
    long Revision { get; }
    Uuid? ActorMemberId { get; }
    DateTimeOffset OccurredAt { get; }
    SignificantChangeAuthorityHeader Header { get; }
    ImmutableContentRef CurrentContent { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef OperationResult { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
}
