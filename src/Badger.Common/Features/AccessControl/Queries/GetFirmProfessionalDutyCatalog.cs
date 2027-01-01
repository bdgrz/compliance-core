using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.firm.professional-duty.catalog.get", 1)]
public sealed record GetFirmProfessionalDutyCatalog
    : IReadOnlyRequest, IRequest<FirmProfessionalDutyCatalogView>, IProfessionalDutyAdministrationRequest, ICallable;
