using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Contracts;

public interface IRiskEvaluationFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid ProgramId { get; }
    Uuid RiskId { get; }
    long Revision { get; }
    long NativeSequence { get; }
    RiskEvaluationAuthorityHeader Header { get; }
    ImmutableContentRef ChangeContent { get; }
    ImmutableContentRef CurrentAuthorityContent { get; }
    ImmutableContentRef? OperationResult { get; }
}
