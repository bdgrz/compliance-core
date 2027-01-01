using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Commands;

[Discriminator("bdgrz.commitment.governance.reviewcommitmentdraft", 1)]
public sealed record ReviewGovernanceCommitmentDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long ExpectedRevision, string Outcome, string Rationale, DateOnly? EffectiveOn = null, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
