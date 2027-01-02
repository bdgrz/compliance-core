using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Services;

/// <summary>Compares the evaluation projection with its event-sourced source revision.</summary>
public sealed class RiskEvaluationReadConsistency(IRiskEvaluationDirectoryReader directory,
    IAggregateReader reader, RiskEvaluationReader evaluations)
{
    public async ValueTask<Result<RiskEvaluationView>> GetAsync(Uuid tenantId, Uuid programId,
        Uuid riskId, long? minimumRevision, CancellationToken ct)
    {
        try
        {
            if (minimumRevision is < 0)
                return Result<RiskEvaluationView>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The minimum risk evaluation revision cannot be negative."));
            var risk = await reader.HydrateAsync(new RiskDraft(tenantId, riskId), ct)
                .ConfigureAwait(false);
            if (!risk.IsCreated || risk.ProgramId != programId)
                return Result<RiskEvaluationView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The risk was not found."));
            var source = await evaluations.ReadAsync(tenantId, programId, riskId, ct).ConfigureAwait(false);
            if (minimumRevision is { } minimum && source.Revision < minimum)
                return Result<RiskEvaluationView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    $"The risk evaluation source has not reached revision {minimum}.",
                    isTransient: true));
            if (source.Revision == 0)
                return Result<RiskEvaluationView>.Success(new RiskEvaluationView(tenantId, programId,
                    riskId, 0, "unassessed", [], null, [], null, null, null));
            var view = await directory.GetAsync(tenantId, riskId, ct).ConfigureAwait(false);
            return view is not null && view.TenantId == tenantId && view.ProgramId == programId &&
                   view.RiskId == riskId && view.Revision >= source.Revision
                ? Result<RiskEvaluationView>.Success(source.ToView() with
                {
                    LatestDecision = source.Owner.LatestDecision?.ToView(),
                })
                : Result<RiskEvaluationView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The risk evaluation projection has not reached the current source revision.",
                    isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<RiskEvaluationView>.Failure(RiskEvaluationReadFailure.Of(failure));
        }
    }
}
