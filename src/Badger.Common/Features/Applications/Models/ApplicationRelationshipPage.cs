using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationRelationshipPage(long RelationshipRevision,
    IReadOnlyList<ApplicationRelationshipView> Items, string? NextCursor);
