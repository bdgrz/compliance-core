using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Contracts;

public interface IPersonNativeFact : INativeOperationFact
{
    PersonHeader Header { get; }
    ImmutableContentRef Content { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef OperationResult { get; }
    bool Changed { get; }
}
