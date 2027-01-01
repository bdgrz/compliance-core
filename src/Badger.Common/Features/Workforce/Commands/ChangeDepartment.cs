using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.department.change", 1)]
public sealed record ChangeDepartment(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    string? Department)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
