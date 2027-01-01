using Cntryl.Portia;
using Badger.Features.Controls.Services;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class PreviewControlImpactHandler(ControlImpactService service)
    : IRequestHandler<PreviewControlImpact, ControlImpactPreview>
{
    public ValueTask<Result<ControlImpactPreview>> HandleAsync(
        IRequestContext<PreviewControlImpact> context, CancellationToken ct) =>
        service.PreviewAsync(context.Request, ct);
}
