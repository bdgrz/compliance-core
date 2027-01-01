using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetFirmProfessionalDutyCatalogHandler(IFirmProfessionalDutyDirectoryReader directory)
    : IRequestHandler<GetFirmProfessionalDutyCatalog, FirmProfessionalDutyCatalogView>
{
    public async ValueTask<Result<FirmProfessionalDutyCatalogView>> HandleAsync(
        IRequestContext<GetFirmProfessionalDutyCatalog> context, CancellationToken ct) =>
        Result<FirmProfessionalDutyCatalogView>.Success(await directory.ListAsync(ct).ConfigureAwait(false));
}
