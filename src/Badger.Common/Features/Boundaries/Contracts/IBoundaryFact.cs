using Cntryl.Portia;
using Badger.Features.Boundaries.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Boundaries.Contracts;

public interface IBoundaryFact : INativeOperationFact
{
    Uuid TenantId { get; }
    BoundaryAuthorityHeader Header { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef Authority { get; }
    ImmutableContentRef? OperationResult { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
}
