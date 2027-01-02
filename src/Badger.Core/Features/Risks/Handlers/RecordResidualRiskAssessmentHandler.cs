using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Services;
namespace Badger.Features.Risks.Handlers;

/// <summary>Admits a residual assessment; <c>RiskDecisionProcess</c> records it.</summary>
public sealed class RecordResidualRiskAssessmentHandler(RiskEvaluationOperations operations, RiskGovernanceReader governance)
    : IRequestHandler<RecordResidualRiskAssessment, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RecordResidualRiskAssessment> context, CancellationToken ct) =>
        operations.RecordResidualAssessmentAsync(context, governance, ct);
}
