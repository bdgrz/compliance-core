using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Commands;

/// <summary>Deletes a never-approved, never-reviewed draft with no retained relationships.</summary>
[Discriminator("bdgrz.policy.draft.discard", 2)]
public sealed record DiscardPolicyDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long ExpectedRevision, string Rationale)
    : IRequest<UnitResult>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
