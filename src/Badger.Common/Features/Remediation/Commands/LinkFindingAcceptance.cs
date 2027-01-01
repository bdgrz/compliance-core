using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>
///     Links an approved risk acceptance (kind risk_acceptance with the risk ID and acceptance ID)
///     or an approved waiver (kind waiver with the waiver ID). It never closes the finding.
/// </summary>
[Discriminator("bdgrz.finding.acceptance.link", 2)]
public sealed record LinkFindingAcceptance(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, string Kind, Uuid RecordId, Uuid? DecisionId = null)
    : IRequest<FindingView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
