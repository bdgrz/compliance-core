using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.draft.get", 1)]
public sealed record GetRiskDraft(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long? MinimumRevision = null) : IReadOnlyRequest, IRequest<RiskDraftView>, IProgramScopedRequest, ICallable;
