using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Commands;

/// <summary>
///     Approves the latest accepted review of the exact draft revision into an immutable effective
///     version. HTTP-only: it is deliberately not an MCP tool.
/// </summary>
[Discriminator("bdgrz.commitment.draft.approve", 2)]
public sealed record ApproveCommitmentDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    long ExpectedRevision, Uuid AcceptedReviewDecisionId, DateOnly EffectiveFrom,
    string Rationale, string ImpactDigest, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
