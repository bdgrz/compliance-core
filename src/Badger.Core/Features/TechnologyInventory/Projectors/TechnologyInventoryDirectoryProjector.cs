using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.TechnologyInventory.Events;
using Badger.Features.TechnologyInventory.Projections;
namespace Badger.Features.TechnologyInventory.Projectors;

public sealed partial class TechnologyInventoryDirectoryProjector(
    ITechnologyInventoryProjection projection)
    : IProjector,
        IProjectorHandler<TechnologyComponentRevisionRecorded>,
        IProjectorHandler<InformationAssetRevisionRecorded>,
        IProjectorHandler<InformationAssetRecorded>,
        IProjectorHandler<InformationAssetDetailsChanged>,
        IProjectorHandler<InformationAssetClassified>,
        IProjectorHandler<InformationAssetOwnerChanged>,
        IProjectorHandler<InformationAssetRetired>,
        IProjectorHandler<DataFlowRevisionRecorded>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TechnologyComponentRevisionRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetRevisionRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetRecorded> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetDetailsChanged> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetClassified> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetOwnerChanged> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<InformationAssetRetired> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<DataFlowRevisionRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
