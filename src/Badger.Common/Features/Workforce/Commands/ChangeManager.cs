using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.manager.change", 1)]
public sealed record ChangeManager(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    Uuid? ManagerPersonId)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
