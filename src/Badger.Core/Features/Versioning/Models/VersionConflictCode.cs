namespace Badger.Features.Versioning.Models;

public enum VersionConflictCode
{
    StaleRevision,
    StaleDraft,
    StaleApprovedVersion,
    ReferencedDraft,
}
