using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Applications.Models;

/// <summary>Keys needed to replace current references without scanning a tenant's boundaries.</summary>
sealed record BoundaryReferenceState(Uuid BoundaryId, Uuid ProgramId,
    Uuid? DraftVersionId, long DraftRevision, IReadOnlyList<Uuid> DraftEntryIds,
    Uuid? ApprovedVersionId, IReadOnlyList<Uuid> ApprovedEntryIds);
