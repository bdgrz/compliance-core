using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Versioning.Services;

/// <summary>Maps Compliance conflict facts at the Portia result boundary.</summary>
public static class VersionConflictRequestErrors
{
    public static RequestError ToRequestError(this VersionConflict conflict) =>
        new(RequestErrorKind.Conflict, conflict.Code switch
        {
            VersionConflictCode.StaleRevision =>
                $"The {conflict.Record} changed. Current revision: {conflict.CurrentRevision}. Reload it and retry.",
            VersionConflictCode.StaleDraft =>
                $"The {conflict.Record} draft changed. Current draft version: {conflict.CurrentVersionId}; revision: {conflict.CurrentRevision}.",
            VersionConflictCode.StaleApprovedVersion =>
                $"The {conflict.Record} has a different approved version. Current approved version: {conflict.CurrentVersionId}.",
            VersionConflictCode.ReferencedDraft =>
                "A reviewed draft is referenced by an immutable decision and cannot be discarded.",
            _ => throw new ArgumentOutOfRangeException(nameof(conflict)),
        });
}
