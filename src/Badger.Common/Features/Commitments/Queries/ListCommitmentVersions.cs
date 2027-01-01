using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.version.list", 1)]
public sealed record ListCommitmentVersions(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<CommitmentVersionView>>, IProgramScopedRequest, ICallable;
