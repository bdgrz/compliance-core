using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Proposes one exact closure revision with resolution evidence and verification rationale.</summary>
[Discriminator("bdgrz.finding.closure.propose", 1)]
public sealed record ProposeFindingClosure(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, Uuid ClosureId, long PreviousProposalRevision, FindingClosureTerms Terms)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
