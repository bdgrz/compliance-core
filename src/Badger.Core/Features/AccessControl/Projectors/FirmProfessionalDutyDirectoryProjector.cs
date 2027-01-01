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

/// <summary>Projects each applied designation change into the catalog read model.</summary>
sealed partial class FirmProfessionalDutyDirectoryProjector(IFirmProfessionalDutyDirectoryProjection projection,
    ProfessionalDutyReader dutyViews)
    : IProjector,
        IProjectorHandler<FirmProfessionalDutyDesignationRecorded>,
        IProjectorHandler<FirmProfessionalDutyDesignationRevoked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<FirmProfessionalDutyDesignationRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await ProjectAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<FirmProfessionalDutyDesignationRevoked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await ProjectAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    async ValueTask ProjectAsync(DomainEvent designation, CancellationToken ct) =>
        await projection.ApplyAsync(await dutyViews.ReadAsync(designation, ct)
            .ConfigureAwait(false), ct).ConfigureAwait(false);
}
