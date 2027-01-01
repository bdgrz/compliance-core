using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.draft.list", 1)]
public sealed record ListRiskDrafts(Uuid TenantId, Uuid ProgramId, int? Limit = null,
    string? Cursor = null) : IReadOnlyRequest, IRequest<Page<RiskDraftView>>, IProgramScopedRequest, ICallable;
