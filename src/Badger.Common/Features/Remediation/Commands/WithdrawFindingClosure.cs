using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>The proposer withdraws the finding's exact current closure proposal.</summary>
[Discriminator("bdgrz.finding.closure.withdraw", 1)]
public sealed record WithdrawFindingClosure(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, Uuid ClosureId, long ProposalRevision)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
