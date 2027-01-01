using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Projections;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Applications.Services;

/// <summary>Shared rules of omission proposals: the proposed row of a missing claim and the alias guards.</summary>
static class ApplicationImportOmissions
{
    public static ApplicationImportRetirementRow RetirementRow(Uuid sourceId, ApplicationImportSourceClaimRecord claim) =>
        new(ApplicationImportEffects.SourceClaimId(sourceId, claim.Observation.SourceRecordId),
            claim.Observation.SourceRecordId, claim.Observation.ApplicationId, claim.LastObservedBatchId,
            claim.Observation.ExpectedApplicationRevision ?? 1, claim.CommittedAt);

    /// <summary>
    ///     A target shared by several claims, or a target a present row of this batch is correlated to, cannot be
    ///     retired by an omission: the omitted alias is not the only observation of that application.
    /// </summary>
    public static bool HasSharedOrPresentAlias(ApplicationImportBatchHistorySnapshot history, ApplicationImportSourceView view,
        IReadOnlyList<ApplicationImportSourceClaimRecord> missing, IReadOnlyList<ApplicationImportStagedRow> rows)
    {
        if (missing.Any(claim => view.Claims.Count(other => other.Observation.ApplicationId ==
                claim.Observation.ApplicationId) != 1))
            return true;
        var targets = missing.Select(claim => claim.Observation.ApplicationId).ToHashSet();
        var present = rows.Select(row => row.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        return rows.Any(row => present.Contains(row.SourceRecordId) &&
            history.GetCorrelation(row.RowId) is { } choice && targets.Contains(choice.ApplicationId));
    }
}
