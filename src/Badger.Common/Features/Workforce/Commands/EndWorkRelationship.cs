using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.end", 1)]
public sealed record EndWorkRelationship(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    DateOnly EndDate, string? Reason = null)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
