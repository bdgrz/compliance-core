using Cntryl.Portia;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Projections;
namespace Badger.Features.AuditPackages.Projectors;

public sealed partial class AuditPackageDirectoryProjector(IAuditPackageDirectoryProjection projection)
    : IProjector,
    IProjectorHandler<AuditPackageCreated>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AuditPackageCreated> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
