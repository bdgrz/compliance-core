using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
namespace Badger.Features.Applications.Commands;

[Discriminator("bdgrz.application.relationship.remove-governed", 1)]
public sealed record RemoveGovernedApplicationRelationship(Uuid TenantId,
    Uuid SourceApplicationId, Uuid TargetApplicationId, string RelationshipType,
    long ExpectedRelationshipRevision, string Reason)
    : IRequest, IApplicationInventoryWriteRequest, ICallable;
