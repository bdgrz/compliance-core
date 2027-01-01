using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.version.get", 1)]
public sealed record GetCommitmentVersion(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    long Version)
    : IReadOnlyRequest, IRequest<CommitmentVersionView>, IProgramScopedRequest, ICallable;
