using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.work-relationship.dates.correct", 1)]
public sealed record CorrectWorkRelationshipDates(Uuid TenantId, Uuid RelationshipId, long ExpectedRevision,
    DateOnly StartDate, DateOnly? EndDate, string Reason)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
