using Cntryl.Portia;
using Badger.Features.Risks.Services;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

public sealed class RecordRiskAssessmentHandler(RiskEvaluationOperations operations, RiskGovernanceReader governance)
    : IRequestHandler<RecordRiskAssessment, RiskAssessmentView>
{
    public ValueTask<Result<RiskAssessmentView>> HandleAsync(IRequestContext<RecordRiskAssessment> context, CancellationToken ct) =>
        operations.RecordAssessmentAsync(context, governance, ct);
}
