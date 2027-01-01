using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.start", 1)]
public sealed record StartWorkRelationship(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    DateOnly StartDate)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
