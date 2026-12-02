using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Risks.Models;
namespace Bdgrz.Compliance.Features.Risks.Queries;

[Discriminator("bdgrz.risk.draft.revisions.list", 1)]
public sealed record ListRiskDraftRevisions(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    int? Limit = null, string? Cursor = null, long? MinimumRiskRevision = null)
    : IReadOnlyRequest, IRequest<Page<RiskDraftRevisionView>>, IProgramScopedRequest, ICallable;
