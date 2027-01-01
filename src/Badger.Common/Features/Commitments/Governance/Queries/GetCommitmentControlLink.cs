using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Queries;

[Discriminator("bdgrz.commitment.governance.getcommitmentcontrollink", 1)]
public sealed record GetCommitmentControlLink(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, Uuid ControlId) : IRequest<CommitmentLinkStatus>, IProgramScopedRequest, ICallable;
