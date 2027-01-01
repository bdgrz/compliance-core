using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Reopens a closed finding; the finding advances to a new generation and keeps its action history.</summary>
[Discriminator("bdgrz.finding.reopen", 2)]
public sealed record ReopenFinding(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, string Reason)
    : IRequest<FindingView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
