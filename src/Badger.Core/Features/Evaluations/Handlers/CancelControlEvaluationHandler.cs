using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Versioning.Services;
namespace Badger.Features.Evaluations.Handlers;

/// <summary>
///     Ends an evaluation that will not be completed, for its evaluator or a program manager. An open retest holds its
///     predecessor's only retest position, so a manager must be able to end one whose evaluator left. An exact retry
///     returns the original view.
/// </summary>
public sealed class CancelControlEvaluationHandler(NativeOperationExecutor operations,
    ControlEvaluationReader evaluations, OperatingAuthority authority, IImmutableContentStore content,
    TimeProvider clock) : IRequestHandler<CancelControlEvaluation, ControlEvaluationView>
{
    const string CommandKind = "CancelControlEvaluation";

    public async ValueTask<Result<ControlEvaluationView>> HandleAsync(
        IRequestContext<CancelControlEvaluation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.EvaluationId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<ControlEvaluationView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A cancellation requires a command id, an evaluation and a non-negative expected revision."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var now = clock.GetUtcNow();
        return await EvaluationWork.RunAsync(operations, evaluations, content, context, request.TenantId,
            request.ProgramId, request.ControlId, request.EvaluationId, request.CommandId, CommandKind,
            AuthoredIntentDigest.Compute(request), request.ExpectedRevision, actor, now, async (state, token) =>
            {
                var manages = await authority.ManagesProgramAsync(request.TenantId, actor, request.ProgramId, token)
                    .ConfigureAwait(false);
                if (ControlEvaluationRules.CheckCancel(state, request, actor.MemberId, manages) is { } failure)
                    return Result<EvaluationChange>.Failure(failure.ToRequestError());
                var after = state.Clone();
                after.Cancel(state.Revision + 1, request.Rationale.Trim());
                return Result<EvaluationChange>.Success(new EvaluationChange(after,
                    (ControlEvaluation owner) => owner.PrepareCancel(request.ExpectedRevision),
                    (ControlEvaluation owner, OperationProvenance provenance, ImmutableContentRef first,
                        ImmutableContentRef operationResult) => owner.Cancel(provenance, request.Rationale, first,
                        operationResult)));
            }, ct).ConfigureAwait(false);
    }
}
