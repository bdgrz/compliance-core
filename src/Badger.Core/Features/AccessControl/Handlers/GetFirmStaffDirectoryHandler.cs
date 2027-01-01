using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetFirmStaffDirectoryHandler(IFirmStaffDirectoryReader directory)
    : IRequestHandler<GetFirmStaffDirectory, FirmStaffDirectoryView>
{
    public async ValueTask<Result<FirmStaffDirectoryView>> HandleAsync(IRequestContext<GetFirmStaffDirectory> context,
        CancellationToken ct) => Result<FirmStaffDirectoryView>.Success(
        await directory.ListAsync(false, ct).ConfigureAwait(false));
}
