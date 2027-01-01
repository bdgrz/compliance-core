using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>Assigns an open request to an active client member with a due date at its owner revision.</summary>
[Discriminator("bdgrz.auditor-requests.assign-auditor-request", 2)]
public sealed record AssignAuditorRequest(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RequestId,
    Uuid OwnerMemberId, DateOnly DueOn, string AssignmentReason, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
