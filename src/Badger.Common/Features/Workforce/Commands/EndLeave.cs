using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.leave.end", 1)]
public sealed record EndLeave(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    DateOnly ReturnDate)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
