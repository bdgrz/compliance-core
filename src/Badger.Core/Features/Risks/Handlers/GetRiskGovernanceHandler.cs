using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

/// <summary>
///     Reads a risk's governance composed from its own owner streams, the authoritative source. Treatment action
///     overdue state is evaluated at read time.
/// </summary>
public sealed class GetRiskGovernanceHandler(IAggregateReader reader, RiskGovernanceReader governance,
    TimeProvider clock, RiskEvaluationReader evaluations) : IRequestHandler<GetRiskGovernance, RiskGovernanceView>
{
    public async ValueTask<Result<RiskGovernanceView>> HandleAsync(
        IRequestContext<GetRiskGovernance> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            var risk = await RiskOwnerResolution.RequireRiskAsync(reader, request.TenantId,
                request.ProgramId, request.RiskId, ct).ConfigureAwait(false);
            if (!risk.IsSuccess)
                return Result<RiskGovernanceView>.Failure(risk.Error);
            RiskGovernanceSnapshot snapshot;
            try
            {
                snapshot = await governance.ReadRiskAsync(request.TenantId, request.ProgramId, request.RiskId, ct)
                    .ConfigureAwait(false);
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result<RiskGovernanceView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The exact risk governance content cannot be verified.", exception is ImmutableContentUnavailableException));
            }

            var evaluation = await evaluations.ReadAsync(request.TenantId, request.ProgramId, request.RiskId, ct).ConfigureAwait(false);
            return Result<RiskGovernanceView>.Success(snapshot.View(request.RiskId,
                evaluation.ToView().Assessments, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<RiskGovernanceView>.Failure(RiskEvaluationReadFailure.Of(failure));
        }
    }
}
