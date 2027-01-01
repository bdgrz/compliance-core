using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>Revises the wording, scope, priority and due date of an open request at its owner revision.</summary>
[Discriminator("bdgrz.auditor-requests.revise-auditor-request", 2)]
public sealed record ReviseAuditorRequest(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RequestId,
    long ExpectedRevision, string Wording, string Scope, string Priority, DateOnly DueOn, string ChangeReason)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
