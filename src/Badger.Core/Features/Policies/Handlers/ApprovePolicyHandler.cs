using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Models;
namespace Badger.Features.Policies.Handlers;

public sealed class ApprovePolicyHandler(PolicyOperations operations, PolicyImpactService impact) : IRequestHandler<ApprovePolicy, PolicyVersionView>
{
    public ValueTask<Result<PolicyVersionView>> HandleAsync(IRequestContext<ApprovePolicy> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result<PolicyVersionView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Policy sign-off requires personal HTTP submission.")));
        var request = context.Request;
        SeparationOfDutiesWaiverProof? proof = null;
        return operations.ExecuteAsync<ApprovePolicy, PolicyVersionView>(context, request.TenantId, request.ProgramId,
            request.PolicyId, request.CommandId, nameof(ApprovePolicy), request.ExpectedRevision,
            async (snapshot, actor, at, token) =>
            {
                if (snapshot.DraftPredecessorVersion is not null)
                {
                    var preview = await impact.PreviewAsync(request.TenantId, request.ProgramId, request.PolicyId,
                        request.ExpectedRevision, token).ConfigureAwait(false);
                    if (!preview.IsSuccess)
                        return Result.Failure(preview.Error!);
                    if (!StringComparer.Ordinal.Equals(preview.Value.Digest, request.ImpactDigest))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The impact preview changed. Reload it before approving."));
                }
                var resolved = await operations.ResolveWaiverAsync(request.TenantId, request.SeparationOfDutiesWaiverId,
                    actor.MemberId, request.PolicyId, snapshot.Revision, SeparationOfDutiesActions.Approve, at, token).ConfigureAwait(false);
                if (!resolved.IsSuccess)
                    return Result.Failure(resolved.Error!);
                proof = resolved.Value;
                return Result.Success;
            },
            (rules, actor, at) => PolicyOperations.Outcome(rules.Approve(request.ProgramId, request.ExpectedRevision, request.CommandId, request.AcceptedReviewDecisionId, request.EffectiveFrom, request.Major, request.Rationale, request.ImpactDigest, actor.Reference, actor.MemberId, at, proof)), () => proof, ct);
    }
}
