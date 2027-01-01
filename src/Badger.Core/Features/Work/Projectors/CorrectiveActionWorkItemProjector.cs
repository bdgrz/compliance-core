using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Readers;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Work.Projections;
namespace Badger.Features.Work.Projectors;

public sealed partial class CorrectiveActionWorkItemProjector(
    ICorrectiveActionWorkItemProjection projection)
    : IProjector, IProjectorHandler<DomainEvent>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<DomainEvent> context, CancellationToken ct)
    {
        var record = context.Source;
        if (record.Event.Metadata.IsAudit || record.Stream.Area is not (FindingAggregate.Area or CorrectiveAction.Area))
            return Result.Success;
        await projection.ApplyAsync(record.Event, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
