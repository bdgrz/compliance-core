using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Projections;

public interface IInventoryRegisterProjection : IProjectionStore
{
    /// <summary>Projects an applied location revision with the complete content it references.</summary>
    ValueTask ApplyAsync(LocationRevisionRecorded ev, LocationContent content, CancellationToken ct = default);

    /// <summary>Projects an applied operational process revision with the complete content it references.</summary>
    ValueTask ApplyAsync(OperationalProcessRevisionRecorded ev, OperationalProcessContent content,
        CancellationToken ct = default);
}
