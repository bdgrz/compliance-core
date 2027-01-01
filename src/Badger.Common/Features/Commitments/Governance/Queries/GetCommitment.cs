using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Queries;

[Discriminator("bdgrz.commitment.governance.getcommitment", 1)]
public sealed record GetCommitment(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId) : IRequest<CommitmentStatus>, IProgramScopedRequest, ICallable;
