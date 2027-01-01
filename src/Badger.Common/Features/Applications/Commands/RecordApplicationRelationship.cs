using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Commands;

[Discriminator("bdgrz.application.relationship.record", 1)]
public sealed record RecordApplicationRelationship(Uuid TenantId, Uuid SourceApplicationId,
    Uuid TargetApplicationId, string RelationshipType)
    : IRequest<PortiaCreateOutcome<ApplicationRelationshipRegistration>>, IApplicationInventoryWriteRequest, ICallable;
