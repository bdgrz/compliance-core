using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Commands;

[Discriminator("bdgrz.application.relationship.remove", 1)]
public sealed record RemoveApplicationRelationship(Uuid TenantId, Uuid ApplicationId,
    Uuid RelationshipId, long ExpectedRelationshipRevision)
    : IRequest<ApplicationRelationshipChange>, IApplicationInventoryWriteRequest, ICallable;
