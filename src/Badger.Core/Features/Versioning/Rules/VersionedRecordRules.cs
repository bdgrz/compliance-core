using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
namespace Badger.Features.Versioning.Rules;

/// <summary>Shared optimistic-version and never-used-draft checks for owning aggregates.</summary>
public static class VersionedRecordRules
{
    public static VersionConflict StaleRevision(string record, long currentRevision) =>
        new(VersionConflictCode.StaleRevision, record, currentRevision);

    public static VersionConflict StaleDraft(string record, Guid currentVersionId,
        long currentRevision) => new(VersionConflictCode.StaleDraft, record,
        currentRevision, currentVersionId);

    public static VersionConflict StaleApprovedVersion(string record, Guid currentVersionId) =>
        new(VersionConflictCode.StaleApprovedVersion, record,
            CurrentVersionId: currentVersionId);

    public static VersionConflict? DraftDiscardConflict(bool everReferenced) =>
        everReferenced
            ? new VersionConflict(VersionConflictCode.ReferencedDraft, "draft")
            : null;
}
