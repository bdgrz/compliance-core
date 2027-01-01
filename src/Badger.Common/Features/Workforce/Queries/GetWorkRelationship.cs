using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

[Discriminator("bdgrz.workforce.work-relationship.get", 1)]
public sealed record GetWorkRelationship(Uuid TenantId, Uuid RelationshipId,
    long? MinimumRevision = null) : IReadOnlyRequest, IRequest<WorkRelationshipView>, IWorkforceRequest, ICallable;
