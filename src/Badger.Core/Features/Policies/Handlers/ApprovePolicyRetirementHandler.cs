using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Models;
namespace Badger.Features.Policies.Handlers;

public sealed class ApprovePolicyRetirementHandler(PolicyOperations operations) : IRequestHandler<ApprovePolicyRetirement, PolicyDecisionView>
{
    public ValueTask<Result<PolicyDecisionView>> HandleAsync(IRequestContext<ApprovePolicyRetirement> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result<PolicyDecisionView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Policy sign-off requires personal HTTP submission.")));
        var request = context.Request;
        SeparationOfDutiesWaiverProof? proof = null;
        return operations.ExecuteAsync<ApprovePolicyRetirement, PolicyDecisionView>(context, request.TenantId, request.ProgramId,
            request.PolicyId, request.CommandId, nameof(ApprovePolicyRetirement), request.ExpectedRevision,
            async (snapshot, actor, at, token) =>
            {
                var resolved = await operations.ResolveWaiverAsync(request.TenantId, request.SeparationOfDutiesWaiverId,
                    actor.MemberId, request.PolicyId, snapshot.Revision, SeparationOfDutiesActions.Approve, at, token).ConfigureAwait(false);
                if (!resolved.IsSuccess)
                    return Result.Failure(resolved.Error!);
                proof = resolved.Value;
                return Result.Success;
            },
            (rules, actor, at) => PolicyOperations.Outcome(rules.ApproveRetirement(request.ProgramId, request.ExpectedRevision, request.CommandId, request.AcceptedReviewDecisionId, request.Rationale, actor.Reference, actor.MemberId, at, proof)), () => proof, ct);
    }
}
