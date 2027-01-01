using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Commitments.Contracts;

public interface ICommitmentFact : INativeOperationFact
{
    Uuid TenantId { get; }
    CommitmentAuthorityHeader Header { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef Authority { get; }
    ImmutableContentRef? OperationResult { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
}
