using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Projections;
namespace Badger.Features.PolicyDistribution.Projectors;

public sealed partial class TrainingRequirementDirectoryProjector(ITrainingRequirementDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<TrainingRequirementDefined>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TrainingRequirementDefined> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
