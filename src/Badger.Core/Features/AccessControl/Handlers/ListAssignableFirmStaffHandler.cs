using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ListAssignableFirmStaffHandler(IFirmStaffDirectoryReader directory)
    : IRequestHandler<ListAssignableFirmStaff, FirmStaffDirectoryView>
{
    public async ValueTask<Result<FirmStaffDirectoryView>> HandleAsync(
        IRequestContext<ListAssignableFirmStaff> context, CancellationToken ct) =>
        Result<FirmStaffDirectoryView>.Success(await directory.ListAsync(true, ct).ConfigureAwait(false));
}
