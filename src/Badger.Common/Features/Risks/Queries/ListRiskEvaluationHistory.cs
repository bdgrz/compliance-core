using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.evaluation.history.list", 1)]
public sealed record ListRiskEvaluationHistory(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    int? Limit = null, string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<RiskEvaluationHistoryEntryView>>, IProgramScopedRequest, ICallable;
