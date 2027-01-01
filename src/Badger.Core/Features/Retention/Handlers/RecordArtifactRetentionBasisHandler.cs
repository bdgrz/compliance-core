using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Retention.Services;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Handlers;

sealed class RecordArtifactRetentionBasisHandler(ArtifactRetentionMutation mutation) : IRequestHandler<RecordArtifactRetentionBasis>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordArtifactRetentionBasis> context, CancellationToken ct) =>
        mutation.RecordBasisAsync(context, ct);
}
