using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Work.Commands;
namespace Badger.Features.Evaluations.Handlers;

/// <summary>
///     Records a minor deviation's disposition on that evaluation's own stream; a waiver must be approved, active,
///     and scoped to the deviation and round. An exact retry returns the original view after later work.
/// </summary>
public sealed class DisposeControlEvaluationDeviationHandler(NativeOperationExecutor operations,
    ControlEvaluationReader evaluations, IAggregateReader reader, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<DisposeControlEvaluationDeviation, ControlEvaluationView>
{
    const string CommandKind = "DisposeControlEvaluationDeviation";

    public async ValueTask<Result<ControlEvaluationView>> HandleAsync(
        IRequestContext<DisposeControlEvaluationDeviation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.EvaluationId == Uuid.Empty || request.DeviationId == Uuid.Empty ||
            request.ExpectedRevision < 0)
            return Result<ControlEvaluationView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A disposition requires a command id, an evaluation, a deviation and a non-negative expected revision."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var now = clock.GetUtcNow();
        return await EvaluationWork.RunAsync(operations, evaluations, content, context, request.TenantId,
            request.ProgramId, request.ControlId, request.EvaluationId, request.CommandId, CommandKind,
            AuthoredIntentDigest.Compute(request), request.ExpectedRevision, actor, now, async (state, token) =>
            {
                SeparationOfDutiesWaiver? waiver = null;
                if (request.WaiverId is { } waiverId)
                    waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, waiverId), token)
                        .ConfigureAwait(false);
                var failure = ControlEvaluationRules.CheckDisposition(state, request, actor.MemberId, now, waiver);
                if (failure is not null)
                    return Result<EvaluationChange>.Failure(failure.ToRequestError());
                var after = state.Clone();
                after.DisposeDeviation(state.Revision + 1, request.DeviationId, request.Disposition,
                    request.Rationale.Trim(), waiver?.Id);
                return Result<EvaluationChange>.Success(new EvaluationChange(after,
                    (ControlEvaluation owner) => owner.PrepareWork(request.ExpectedRevision),
                    (ControlEvaluation owner, OperationProvenance provenance, ImmutableContentRef first,
                        ImmutableContentRef operationResult) => owner.DisposeDeviation(provenance,
                        request.DeviationId, request.Disposition, request.Rationale, waiver?.Id, first,
                        operationResult)));
            }, ct).ConfigureAwait(false);
    }
}
