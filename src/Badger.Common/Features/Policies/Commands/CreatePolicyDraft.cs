using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

[Discriminator("bdgrz.policy.draft.create", 2)]
public sealed record CreatePolicyDraft(Uuid PolicyId, Uuid TenantId, Uuid ProgramId, string Identifier,
    PolicyContent Content)
    : IRequest<PolicyRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => PolicyId;
}
