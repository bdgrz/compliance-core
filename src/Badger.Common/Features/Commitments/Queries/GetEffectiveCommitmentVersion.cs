using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.version.effective.get", 1)]
public sealed record GetEffectiveCommitmentVersion(Uuid TenantId, Uuid ProgramId,
    Uuid DraftId, DateOnly EffectiveOn)
    : IReadOnlyRequest, IRequest<CommitmentVersionView>, IProgramScopedRequest, ICallable;
