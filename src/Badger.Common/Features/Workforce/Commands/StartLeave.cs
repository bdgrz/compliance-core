using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.leave.start", 1)]
public sealed record StartLeave(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    DateOnly FromDate)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
