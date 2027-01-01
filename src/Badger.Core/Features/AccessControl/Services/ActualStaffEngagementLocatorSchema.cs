using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Services;

static class ActualStaffEngagementLocatorSchema
{
    public static readonly KvDirectoryIndex<ActualStaffEngagementLocatorView> ByStaff = new(
        "by_staff", 1, static row => [row.StaffMemberId.ToString(), row.UserId.ToString(), row.LocatorId.ToString()]);

    public static readonly KvDirectory<ActualStaffEngagementLocatorView, Uuid> Rows = new(
        "actual_staff", ComplianceCoreJsonContext.Default.ActualStaffEngagementLocatorView,
        static row => row.LocatorId, static id => [id.ToString()], [ByStaff]);
}
