using Cntryl.Portia;
using Badger.Features.Controls.Services;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class GetControlDraftHandler(ControlDraftReadConsistency consistency)
    : IRequestHandler<GetControlDraft, ControlDraftView>
{
    public ValueTask<Result<ControlDraftView>> HandleAsync(
        IRequestContext<GetControlDraft> context, CancellationToken ct) =>
        consistency.GetAsync(context.Request.TenantId, context.Request.ProgramId,
            context.Request.ControlId, context.Request.MinimumRevision, ct);
}
