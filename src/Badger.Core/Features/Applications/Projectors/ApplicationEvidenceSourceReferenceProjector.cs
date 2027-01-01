using Cntryl.Portia;
using Badger.Features.Applications.Readers;
using Badger.Features.Evidence.Events;
namespace Badger.Features.Applications.Projectors;

public sealed partial class ApplicationEvidenceSourceReferenceProjector(
    IApplicationEvidenceSourceReferenceProjection projection)
    : IProjector,
      IProjectorHandler<EvidenceSupportLinked>, IProjectorHandler<EvidenceSupportWithdrawn>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<EvidenceSupportWithdrawn> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        if (context.Source.Stream != new EventStreamAddress(ev.TenantId.ToString(), "evidence-support",
                ev.SubjectId.ToString()) || context.Source.ResourceOffset != 1)
            throw new InvalidOperationException(
                "The evidence support withdrawal is not in its canonical source stream.");
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<EvidenceSupportLinked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
