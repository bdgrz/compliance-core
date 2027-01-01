using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Readers;

sealed class FitzFirmStaffDirectory(IKvClient client)
    : FitzKvProjectionStore(client, "kv://bdgrz/firm-staff-directory-v1/projection", ProjectorName),
        IFirmStaffDirectoryProjection, IFirmStaffDirectoryReader
{
    public const string ProjectorName = "FirmStaffDirectoryV1";
    const int PageSize = 200;

    public async ValueTask ApplyAsync(FirmStaffMemberView staff, CancellationToken ct = default)
    {
        var current = await FirmStaffDirectorySchema.Staff.GetAsync(Transaction, staff.StaffMemberId, ct)
            .ConfigureAwait(false);
        if (current is null)
        {
            if (staff.Revision != 1)
                throw new InvalidOperationException("A staff record cannot project before its registration.");
            await FirmStaffDirectorySchema.Staff.InsertAsync(Transaction, staff, ct).ConfigureAwait(false);
            return;
        }

        if (staff.Revision <= current.Revision)
            return;
        if (staff.Revision != current.Revision + 1 || staff.UserId != current.UserId ||
            staff.Practice != current.Practice || staff.SourceReference != current.SourceReference)
            throw new InvalidOperationException("A staff change must follow its predecessor and keep its identity.");
        await FirmStaffDirectorySchema.Staff.ReplaceAsync(Transaction, current, staff, ct).ConfigureAwait(false);
    }

    public async ValueTask<FirmStaffDirectoryView> ListAsync(bool activeOnly, CancellationToken ct = default)
    {
        var staff = new List<FirmStaffMemberView>();
        string? cursor = null;
        do
        {
            await using var tx = await BeginReadAsync(FirmStaffContent.Realm, ct).ConfigureAwait(false);
            var page = await FirmStaffDirectorySchema.Staff.QueryAsync(tx, FirmStaffDirectorySchema.ById.Query()
                .Take(PageSize).After(cursor), ct).ConfigureAwait(false);
            staff.AddRange(page.Items.Where(item => !activeOnly || item.IsActive));
            cursor = page.NextCursor;
        } while (cursor is not null);
        return new FirmStaffDirectoryView(Array.AsReadOnly(staff
            .OrderBy(item => item.StaffMemberId.ToString(), StringComparer.Ordinal).ToArray()));
    }
}
