using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

[Discriminator("bdgrz.policy.impact.preview", 1)]
public sealed record PreviewPolicyImpact(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedRevision)
    : IReadOnlyRequest, IRequest<PolicyImpactPreview>, IProgramReadRequest, ICallable;
