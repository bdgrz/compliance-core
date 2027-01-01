using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.firm-staff.list", 1)]
public sealed record GetFirmStaffDirectory
    : IReadOnlyRequest, IRequest<FirmStaffDirectoryView>, IFirmStaffAdministrationRequest, ICallable;
