using Cntryl.Portia;
using Badger.Features.Policies.Rules;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
namespace Badger.Features.Policies.Handlers;

public sealed class PreviewPolicyImpactHandler(PolicyImpactService impact)
    : IRequestHandler<PreviewPolicyImpact, PolicyImpactPreview>
{
    public ValueTask<Result<PolicyImpactPreview>> HandleAsync(
        IRequestContext<PreviewPolicyImpact> context, CancellationToken ct)
    {
        var request = context.Request;
        return impact.PreviewAsync(request.TenantId, request.ProgramId, request.PolicyId,
            request.ExpectedRevision, ct);
    }
}
