using Cntryl.Portia;
using Badger.Features.Controls.History;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Projections;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Controls.Projectors;

public sealed partial class ControlDraftHistoryDirectoryV1Projector(IControlDraftHistoryDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<ControlDraftCreated>, IProjectorHandler<ControlDraftRevised>, IProjectorHandler<ControlDraftDiscarded>, IProjectorHandler<ControlReviewed>, IProjectorHandler<ControlApproved>, IProjectorHandler<ControlSuccessorProposed>, IProjectorHandler<ControlRetirementProposed>, IProjectorHandler<ControlRetired>, IProjectorHandler<ControlProposalWithdrawn>, IProjectorHandler<ControlOwnerPersonDesignated>, IProjectorHandler<ResponsibilityAssigned>, IProjectorHandler<ResponsibilityRevoked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlDraftCreated> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlDraftRevised> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlDraftDiscarded> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlReviewed> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlApproved> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlSuccessorProposed> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlRetirementProposed> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlRetired> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlProposalWithdrawn> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlOwnerPersonDesignated> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ResponsibilityAssigned> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ResponsibilityRevoked> context, CancellationToken ct)
    {
        var value = context.Trigger;
        await projection.ApplyAsync(value, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
