using Cntryl.Portia;
using Badger.Features.Controls.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.Policies.Readers;
namespace Badger.Features.Policies.Handlers;

public sealed class ListPolicyDecisionsHandler(PolicyReader reader)
    : IRequestHandler<ListPolicyDecisions, Page<PolicyDecisionView>>
{
    public async ValueTask<Result<Page<PolicyDecisionView>>> HandleAsync(
        IRequestContext<ListPolicyDecisions> context, CancellationToken ct)
    {
        var request = context.Request;
        var policy = await PolicySource.ReadAsync(reader, request.TenantId, request.ProgramId,
            request.PolicyId, ct).ConfigureAwait(false);
        return policy.IsSuccess
            ? ControlActivationSource.Paginate(policy.Value.ReadDecisions(), request.Limit,
                request.Cursor, "policy decisions")
            : Result<Page<PolicyDecisionView>>.Failure(policy.Error);
    }
}
