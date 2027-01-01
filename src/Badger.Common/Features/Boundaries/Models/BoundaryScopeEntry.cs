using Cntryl.Portia;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryScopeEntry(Uuid EntryId, string Kind, string SubjectType,
    string Subject, Uuid? GovernedRecordId, string OwnerReference,
    string Rationale, bool Unresolved);
