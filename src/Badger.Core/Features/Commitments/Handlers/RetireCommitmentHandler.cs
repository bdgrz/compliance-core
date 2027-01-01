using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Commitments.Commands;
namespace Badger.Features.Commitments.Handlers;

public sealed class RetireCommitmentHandler(CommitmentOperations operations) : IRequestHandler<RetireCommitment>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RetireCommitment> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Commitment retirement requires personal HTTP submission.")));
        var request = context.Request;
        return operations.ExecuteUnitAsync(context, request.TenantId, request.ProgramId, request.CommitmentId, request.CommandId,
            nameof(RetireCommitment), request.ExpectedRevision, (_, _, _, _) => CommitmentOperations.Ready(),
            (rules, actor, at) => CommitmentOperations.Outcome(rules.Retire(request.ProgramId, request.ExpectedRevision,
                request.EffectiveOn, request.Rationale, actor.MemberId, actor.Display, at)), null, null, ct);
    }
}
