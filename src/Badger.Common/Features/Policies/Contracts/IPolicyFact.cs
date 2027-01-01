using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Policies.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Policies.Contracts;

public interface IPolicyFact : INativeOperationFact
{
    Uuid TenantId { get; }
    PolicyAuthorityHeader Header { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef Authority { get; }
    ImmutableContentRef? OperationResult { get; }
    long NativeSequence { get; }
}
