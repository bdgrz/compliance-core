using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.impact.preview", 1)]
public sealed record PreviewCommitmentImpact(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    long ExpectedRevision)
    : IReadOnlyRequest, IRequest<CommitmentImpactPreview>, IProgramScopedRequest, ICallable;
