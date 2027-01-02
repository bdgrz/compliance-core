using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Discards a response that was never delivered, so an abandoned draft does not hold up the resolution of its
///     request. A discarded response stays readable and takes no further change.
/// </summary>
[Discriminator("bdgrz.auditor-requests.discard-audit-response-draft", 1)]
public sealed record DiscardAuditResponseDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RequestId,
    Uuid ResponseId, string Reason, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
