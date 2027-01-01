using Cntryl.Portia;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Events;
namespace Badger.Features.Applications.Projectors;

public sealed partial class ApplicationIncomingRelationshipProjector(
    IApplicationIncomingRelationshipProjection projection)
    : IProjector,
      IProjectorHandler<ApplicationRelationshipAdded>,
      IProjectorHandler<ApplicationRelationshipRemoved>,
      IProjectorHandler<ApplicationRelationshipRecorded>,
      IProjectorHandler<ApplicationRelationshipGovernedRemoved>,
      IProjectorHandler<ApplicationRelationshipApproved>
{
    public const string ProjectorName = "ApplicationIncomingRelationshipsV1";

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRelationshipAdded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRelationshipRemoved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRelationshipRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRelationshipGovernedRemoved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRelationshipApproved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
