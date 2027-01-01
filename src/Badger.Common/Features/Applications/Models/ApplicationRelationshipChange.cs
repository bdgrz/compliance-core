using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationRelationshipChange(Uuid RelationshipId,
    long RelationshipRevision, string State);
