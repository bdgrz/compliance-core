using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.service-identity.enable", 1)]
public sealed record EnableServiceIdentity(Uuid TenantId, Uuid ServiceIdentityId, long ExpectedRevision)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
