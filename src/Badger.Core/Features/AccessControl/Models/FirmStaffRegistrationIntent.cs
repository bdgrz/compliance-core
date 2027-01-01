using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The frozen terms of one staff registration: normalized source values and the authenticated operator. Claim and
///     completion copy it; status changes cannot replace the user, practice or source.
/// </summary>
public sealed record FirmStaffRegistrationIntent(DurableIntentHeader Header, Uuid StaffMemberId,
    Uuid CanonicalUserId, string Practice, string SourceReference, string InitialStatus)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "firm-staff-registration-intent.v1";

    /// <summary>The only initial status; a registered staff member starts active.</summary>
    public const string ActiveStatus = "active";
}
