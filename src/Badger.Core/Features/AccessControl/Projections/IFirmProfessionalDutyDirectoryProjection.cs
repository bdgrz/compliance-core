using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Writes the current designation of one owner into the catalog read model.</summary>
public interface IFirmProfessionalDutyDirectoryProjection : IProjectionStore
{
    /// <summary>Stores <paramref name="designation" /> when it is the next revision of its owner.</summary>
    ValueTask ApplyAsync(FirmProfessionalDutyDesignationView designation, CancellationToken ct = default);
}
