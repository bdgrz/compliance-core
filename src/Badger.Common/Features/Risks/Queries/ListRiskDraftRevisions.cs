using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.draft.revisions.list", 1)]
public sealed record ListRiskDraftRevisions(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    int? Limit = null, string? Cursor = null, long? MinimumRiskRevision = null)
    : IReadOnlyRequest, IRequest<Page<RiskDraftRevisionView>>, IProgramScopedRequest, ICallable;
