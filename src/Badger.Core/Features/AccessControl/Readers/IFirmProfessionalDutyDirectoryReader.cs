using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Readers;

/// <summary>Reads the professional-duty catalog read model; it has no size cap.</summary>
public interface IFirmProfessionalDutyDirectoryReader
{
    /// <summary>Lists every retained designation ordered by designation id.</summary>
    ValueTask<FirmProfessionalDutyCatalogView> ListAsync(CancellationToken ct = default);
}
