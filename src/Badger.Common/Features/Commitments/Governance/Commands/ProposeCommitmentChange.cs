using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Commands;

[Discriminator("bdgrz.commitment.governance.proposecommitmentchange", 1)]
public sealed record ProposeCommitmentChange(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long ExpectedRevision, CommitmentTerms Terms)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
