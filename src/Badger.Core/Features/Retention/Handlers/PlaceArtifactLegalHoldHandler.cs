using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Retention.Services;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Handlers;

sealed class PlaceArtifactLegalHoldHandler(ArtifactRetentionMutation mutation) : IRequestHandler<PlaceArtifactLegalHold>
{
    public ValueTask<Result> HandleAsync(IRequestContext<PlaceArtifactLegalHold> context, CancellationToken ct) =>
        mutation.PlaceAsync(context, ct);
}
