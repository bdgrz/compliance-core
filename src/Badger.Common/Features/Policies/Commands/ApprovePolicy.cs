using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

/// <summary>
///     The personal approval that makes the exact reviewed revision an immutable effective
///     version. HTTP-only. A successor requires the acknowledged impact preview digest.
/// </summary>
[Discriminator("bdgrz.policy.approve", 2)]
public sealed record ApprovePolicy(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedRevision, Uuid AcceptedReviewDecisionId, DateOnly EffectiveFrom, bool Major,
    string Rationale, string? ImpactDigest = null, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest<PolicyVersionView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
    string IProgramScopedRequest.RequiredPermission => "policies.approve";
}
