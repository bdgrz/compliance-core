using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Projections;

public interface IApplicationImportDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent ev, CancellationToken ct = default);

    /// <summary>Projects the staged observation with its complete rows, read from the immutable rows manifest.</summary>
    ValueTask ApplyStagedAsync(ApplicationImportStaged staged, IReadOnlyList<ApplicationImportStagedRow> rows,
        CancellationToken ct = default);
}
