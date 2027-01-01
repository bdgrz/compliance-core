using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Projections;
using Badger.Features.Work.Commands;
namespace Badger.Features.AdvisorCollaboration.Projectors;

/// <summary>Projects each feedback thread's facts into the accountable work item read model.</summary>
public sealed partial class AdvisorFeedbackWorkItemProjector(
    IAdvisorFeedbackWorkItemProjection projection)
    : IProjector,
      IProjectorHandler<AdvisorFeedbackRecorded>,
      IProjectorHandler<AdvisorFeedbackCorrected>,
      IProjectorHandler<AdvisorFeedbackResponded>,
      IProjectorHandler<AdvisorFeedbackResolved>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AdvisorFeedbackRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AdvisorFeedbackCorrected> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AdvisorFeedbackResponded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AdvisorFeedbackResolved> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
