using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Changes severity, owner, due date, affected scope, or root cause with a reason.</summary>
[Discriminator("bdgrz.finding.revise", 2)]
public sealed record ReviseFinding(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, string Severity, Uuid OwnerMemberId, DateOnly DueOn,
    string AffectedScope, string? RootCause, string Reason)
    : IRequest<FindingView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
