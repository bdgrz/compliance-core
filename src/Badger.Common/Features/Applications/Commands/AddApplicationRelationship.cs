using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Commands;

[Discriminator("bdgrz.application.relationship.add", 1)]
public sealed record AddApplicationRelationship(Uuid TenantId, Uuid ApplicationId,
    Uuid RelationshipId, long ExpectedRelationshipRevision, Uuid TargetApplicationId,
    string RelationshipType) : IRequest<ApplicationRelationshipChange>,
    IApplicationInventoryWriteRequest, ICallable;
