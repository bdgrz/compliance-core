using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Commands;

[Discriminator("bdgrz.commitment.governance.linkcommitmenttocontrol", 1)]
public sealed record LinkCommitmentToControl(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, Uuid ControlId, long ExpectedRevision, string Rationale)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
