using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Projections;
namespace Badger.Features.Workforce.Projectors;

public sealed partial class ServiceIdentityDirectoryProjector(
    IServiceIdentityDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<ServiceIdentityRecorded>, IProjectorHandler<ServiceIdentityRevised>,
      IProjectorHandler<ServiceIdentityOwnerChanged>, IProjectorHandler<ServiceIdentityPurposeChanged>, IProjectorHandler<ServiceIdentityReviewed>, IProjectorHandler<ServiceIdentityDisabled>, IProjectorHandler<ServiceIdentityEnabled>, IProjectorHandler<ServiceIdentityRetired>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityOwnerChanged> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityPurposeChanged> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityReviewed> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityDisabled> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityEnabled> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceIdentityRetired> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Trigger, ct).ConfigureAwait(false);
        return Result.Success;
    }

}
