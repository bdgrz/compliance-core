using Cntryl.Portia;
using Badger.Features.Risks.Services;
using Badger.Features.Risks.Commands;
namespace Badger.Features.Risks.Handlers;

public sealed class ChooseRiskTreatmentHandler(RiskEvaluationOperations operations) : IRequestHandler<ChooseRiskTreatment>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ChooseRiskTreatment> context, CancellationToken ct) => operations.ChooseTreatmentAsync(context, ct);
}
