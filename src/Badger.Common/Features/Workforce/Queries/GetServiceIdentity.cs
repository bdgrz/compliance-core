using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

[Discriminator("bdgrz.workforce.service-identity.get", 1)]
public sealed record GetServiceIdentity(Uuid TenantId, Uuid ServiceIdentityId,
    long? MinimumRevision = null) : IReadOnlyRequest, IRequest<ServiceIdentityView>, IWorkforceRequest, ICallable;
