using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
using Badger.Features.NamedRecords.Processes;
namespace Badger.Features.AccessControl.Projectors;

/// <summary>Projects each staff record's change facts into the directory read model.</summary>
sealed partial class FirmStaffDirectoryProjector(IFirmStaffDirectoryProjection projection,
    FirmStaffViews views)
    : IProjector,
        IProjectorHandler<FirmStaffChangeRecorded>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<FirmStaffChangeRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(await views.ReadAsync(ev, ct)
            .ConfigureAwait(false), ct).ConfigureAwait(false);
        return Result.Success;
    }
}
