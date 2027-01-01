using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

[Discriminator("bdgrz.policy.retirement.propose", 2)]
public sealed record ProposePolicyRetirement(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedVersion, DateOnly EffectiveUntil, string Rationale)
    : IRequest<PolicyRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
