using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Projections;

static class FirmStaffDirectorySchema
{
    public static readonly KvDirectoryIndex<FirmStaffMemberView> ById = new(
        "by_staff_member_id", 1, static staff => [staff.StaffMemberId.ToString()]);

    /// <summary>Current view of every registered staff record, keyed by staff member id.</summary>
    public static readonly KvDirectory<FirmStaffMemberView, Uuid> Staff = new(
        "firm-staff-by-id",
        ComplianceCoreJsonContext.Default.FirmStaffMemberView,
        static staff => staff.StaffMemberId,
        static staffMemberId => [staffMemberId.ToString()],
        [ById]);
}
