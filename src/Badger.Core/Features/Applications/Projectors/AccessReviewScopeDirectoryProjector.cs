using Cntryl.Portia;
using Badger.Features.Applications.Services;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Projections;
namespace Badger.Features.Applications.Projectors;

public sealed partial class AccessReviewScopeDirectoryProjector(
    IAccessReviewScopeDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<AccessReviewScopeDecided>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessReviewScopeDecided> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
