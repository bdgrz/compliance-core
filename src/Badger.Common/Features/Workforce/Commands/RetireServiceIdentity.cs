using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.service-identity.retire", 1)]
public sealed record RetireServiceIdentity(Uuid TenantId, Uuid ServiceIdentityId, long ExpectedRevision, string? Reason = null)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
