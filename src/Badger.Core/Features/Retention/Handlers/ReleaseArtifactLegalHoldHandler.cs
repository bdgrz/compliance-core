using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Retention.Services;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Handlers;

sealed class ReleaseArtifactLegalHoldHandler(ArtifactRetentionMutation mutation) : IRequestHandler<ReleaseArtifactLegalHold>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReleaseArtifactLegalHold> context, CancellationToken ct) =>
        mutation.ReleaseAsync(context, ct);
}
