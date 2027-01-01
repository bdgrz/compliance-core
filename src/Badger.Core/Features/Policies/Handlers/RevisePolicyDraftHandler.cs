using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Models;
namespace Badger.Features.Policies.Handlers;

public sealed class RevisePolicyDraftHandler(PolicyOperations operations) : IRequestHandler<RevisePolicyDraft, PolicyRegistration>
{
    public ValueTask<Result<PolicyRegistration>> HandleAsync(IRequestContext<RevisePolicyDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync<RevisePolicyDraft, PolicyRegistration>(context, request.TenantId, request.ProgramId,
            request.PolicyId, request.CommandId, nameof(RevisePolicyDraft), request.ExpectedRevision,
            (_, _, _, _) => PolicyOperations.Ready(),
            (rules, actor, at) => PolicyOperations.Outcome(rules.Revise(request.ProgramId, request.ExpectedRevision, request.Content, actor.Reference, actor.MemberId, at)), null, ct);
    }
}
