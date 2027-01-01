using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

/// <summary>Approves the reviewed pending retirement. HTTP-only personal approval.</summary>
[Discriminator("bdgrz.policy.retire", 2)]
public sealed record ApprovePolicyRetirement(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedRevision, Uuid AcceptedReviewDecisionId, string Rationale,
    Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest<PolicyDecisionView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
    string IProgramScopedRequest.RequiredPermission => "policies.approve";
}
