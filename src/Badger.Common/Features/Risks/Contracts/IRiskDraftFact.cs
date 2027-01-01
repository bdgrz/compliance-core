using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Contracts;

public interface IRiskDraftFact : INativeOperationFact
{
    RiskDraftAuthorityHeader Header { get; }
    ImmutableContentRef Content { get; }
    ImmutableContentRef? OperationResult { get; }
    long NativeSequence { get; }
}
