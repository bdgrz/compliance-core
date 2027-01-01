using Cntryl.Portia;
using Badger.Features.Risks.Services;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
namespace Badger.Features.Risks.Handlers;

public sealed class GetRiskDraftHandler(RiskDraftReadConsistency consistency)
    : IRequestHandler<GetRiskDraft, RiskDraftView>
{
    public ValueTask<Result<RiskDraftView>> HandleAsync(
        IRequestContext<GetRiskDraft> context, CancellationToken ct) =>
        consistency.GetAsync(context.Request.TenantId, context.Request.ProgramId,
            context.Request.RiskId, context.Request.MinimumRevision, ct);
}
