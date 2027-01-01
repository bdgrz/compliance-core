using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.sod-waiver.get", 1)]
public sealed record GetSeparationOfDutiesWaiver(Uuid TenantId, Uuid WaiverId)
    : IReadOnlyRequest, IRequest<SeparationOfDutiesWaiverView>, ISeparationOfDutiesWaiverAdminRequest, ICallable;
