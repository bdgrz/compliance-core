using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.draft.revision.get", 1)]
public sealed record GetRiskDraftRevision(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long Revision) : IReadOnlyRequest, IRequest<RiskDraftRevisionView>, IProgramScopedRequest, ICallable;
