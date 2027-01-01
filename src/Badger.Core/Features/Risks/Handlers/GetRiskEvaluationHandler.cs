using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

/// <summary>
///     Reads the projected evaluation and evaluates status at read time, including open
///     reassessment triggers from the risk's governance owners.
/// </summary>
public sealed class GetRiskEvaluationHandler(RiskEvaluationReadConsistency consistency,
    RiskGovernanceReader governanceReader, TimeProvider clock)
    : IRequestHandler<GetRiskEvaluation, RiskEvaluationView>
{
    public async ValueTask<Result<RiskEvaluationView>> HandleAsync(
        IRequestContext<GetRiskEvaluation> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            var view = await consistency.GetAsync(request.TenantId, request.ProgramId,
                request.RiskId, request.MinimumRevision, ct).ConfigureAwait(false);
            if (!view.IsSuccess)
                return view;
            var governance = await governanceReader.ReadRiskAsync(request.TenantId, request.ProgramId,
                request.RiskId, ct).ConfigureAwait(false);
            var triggers = governance.OpenTriggers(request.RiskId, view.Value.Assessments);
            return Result<RiskEvaluationView>.Success(RiskEvaluationStatus.AsOf(view.Value with
            {
                OpenReassessmentTriggers = triggers,
            }, clock.GetUtcNow()));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<RiskEvaluationView>.Failure(RiskEvaluationReadFailure.Of(failure));
        }
    }
}
