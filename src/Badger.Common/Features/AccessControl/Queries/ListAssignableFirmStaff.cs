using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.firm-staff.assignable.list", 1)]
public sealed record ListAssignableFirmStaff(Uuid TenantId)
    : IReadOnlyRequest, IRequest<FirmStaffDirectoryView>, IIndependenceAdministrationRequest, ICallable;
