using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.draft.revision.get", 1)]
public sealed record GetCommitmentDraftRevision(Uuid TenantId, Uuid ProgramId,
    Uuid DraftId, long Revision)
    : IReadOnlyRequest, IRequest<CommitmentDraftRevisionView>, IProgramScopedRequest, ICallable;
