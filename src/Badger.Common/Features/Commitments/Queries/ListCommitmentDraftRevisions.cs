using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.draft.revision.list", 1)]
public sealed record ListCommitmentDraftRevisions(Uuid TenantId, Uuid ProgramId,
    Uuid DraftId, int? Limit = null, string? Cursor = null,
    long? MinimumDraftRevision = null)
    : IReadOnlyRequest, IRequest<Page<CommitmentDraftRevisionView>>, IProgramScopedRequest, ICallable;
