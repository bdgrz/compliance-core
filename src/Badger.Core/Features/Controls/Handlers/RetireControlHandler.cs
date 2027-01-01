using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class RetireControlHandler(ControlOperations operations, ControlImpactService impact,
    ControlLifecycleReleaseGate releaseGate) : IRequestHandler<RetireControl>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RetireControl> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Control decision requires a personal HTTP invocation.")));
        var request = context.Request;
        SeparationOfDutiesWaiverProof? waiver = null;
        return operations.ExecuteUnitAsync(context, request.TenantId, request.ProgramId, request.ControlId,
            request.CommandId, nameof(RetireControl), request.ExpectedRevision,
            async (snapshot, actor, at, token) =>
            {
                if (!releaseGate.IsEnabled)
                    return Result.Failure(ControlLifecycleReleaseGate.Unavailable);
                var confirmed = await impact.ConfirmAsync(new PreviewControlImpact(request.TenantId,
                    request.ProgramId, request.ControlId, request.ExpectedRevision), request.ImpactDigest, token)
                    .ConfigureAwait(false);
                if (!confirmed.IsSuccess)
                    return confirmed;
                if (snapshot.PendingTargetId is not { } target)
                    return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The Control has no pending retirement."));
                var proof = await operations.ResolveWaiverAsync(request.TenantId, request.SeparationOfDutiesWaiverId,
                    actor.MemberId, request.ControlId, target, request.ExpectedRevision,
                    SeparationOfDutiesActions.Approve, at, token).ConfigureAwait(false);
                waiver = proof.IsSuccess ? proof.Value : null;
                return proof.IsSuccess ? Result.Success : Result.Failure(proof.Error!);
            },
            (rules, actor, at) => ControlOperations.Outcome(rules.Retire(request.ProgramId, request.ExpectedRevision,
                request.CommandId, request.AcceptedReviewDecisionId, request.ImpactDigest, request.Rationale,
                actor.MemberId, actor.Display, at, waiver)), null, () => waiver is null ? [] : [waiver], ct);
    }
}
