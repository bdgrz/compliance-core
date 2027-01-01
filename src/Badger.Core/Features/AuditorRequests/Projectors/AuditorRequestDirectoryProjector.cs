using Cntryl.Portia;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Projections;
namespace Badger.Features.AuditorRequests.Projectors;

public sealed partial class AuditorRequestDirectoryProjector(IAuditorRequestDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<AuditorRequestRecorded>, IProjectorHandler<AuditorSampleSelectionAdmitted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AuditorRequestRecorded> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AuditorSampleSelectionAdmitted> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
