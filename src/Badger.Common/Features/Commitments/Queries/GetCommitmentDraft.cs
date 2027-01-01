using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.draft.get", 1)]
public sealed record GetCommitmentDraft(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<CommitmentDraftView>, IProgramScopedRequest, ICallable;
