using Cntryl.Portia;
using Badger.Features.Providers.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
namespace Badger.Features.Providers.Handlers;

public sealed class PreviewProviderChangeHandler(ProviderChangeImpactService impact)
    : IRequestHandler<PreviewProviderChange, ProviderChangeImpactPreview>
{
    public ValueTask<Result<ProviderChangeImpactPreview>> HandleAsync(
        IRequestContext<PreviewProviderChange> context, CancellationToken ct)
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        return impact.PreviewAsync(context.Request, userId, ct);
    }
}
