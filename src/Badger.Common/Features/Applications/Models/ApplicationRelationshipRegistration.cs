using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationRelationshipRegistration(Uuid RelationshipId,
    long Revision, string Status);
