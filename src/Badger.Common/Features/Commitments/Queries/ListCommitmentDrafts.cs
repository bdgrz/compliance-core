using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.draft.list", 1)]
public sealed record ListCommitmentDrafts(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<CommitmentDraftView>>, IProgramScopedRequest, ICallable;
