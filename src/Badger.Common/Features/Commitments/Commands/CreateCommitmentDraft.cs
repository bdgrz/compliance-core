using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Commands;

[Discriminator("bdgrz.commitment.draft.create", 2)]
public sealed record CreateCommitmentDraft(Uuid DraftId, Uuid TenantId, Uuid ProgramId, Uuid ServiceId,
    string Kind, string Identifier, string Statement, string Context, string SourceReference,
    Uuid? ProviderId = null)
    : IRequest<CommitmentDraftRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => DraftId;
}
