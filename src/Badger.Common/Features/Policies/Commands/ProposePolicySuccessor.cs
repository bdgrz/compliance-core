using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

/// <summary>Opens a successor draft from the exact current approved version.</summary>
[Discriminator("bdgrz.policy.successor.propose", 2)]
public sealed record ProposePolicySuccessor(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedVersion, PolicyContent Content)
    : IRequest<PolicyRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
