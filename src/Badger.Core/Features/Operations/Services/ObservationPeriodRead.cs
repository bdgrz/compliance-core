using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Services;

/// <summary>Reads complete scalar command authority; immutable body availability does not erase an accepted lifecycle decision.</summary>
static class ObservationPeriodRead
{
    public static async ValueTask<Result<ObservationPeriodView>> GetAsync(IAggregateReader reader, Uuid tenantId,
        Uuid programId, Uuid periodId, CancellationToken ct)
    {
        var owner = await reader.HydrateAsync(new TypeIIPeriod(tenantId, programId, periodId), ct).ConfigureAwait(false);
        return owner.Header is { } header && header.TenantId == tenantId && header.ProgramId == programId && header.PeriodId == periodId
            ? Result<ObservationPeriodView>.Success(new ObservationPeriodView(tenantId, programId, periodId, header.ExaminationId,
                header.TypeIIPlanId, header.TypeIIPlanVersion, header.Status, header.Revision, header.PeriodStart, header.PeriodEnd,
                header.ExpectedOccurrenceCount, owner.Pending is TypeIIPeriodAmendmentAccepted ? owner.PendingOperationId : null,
                header.ValidationStatus, header.LatestCloseSnapshotId, header.LatestCloseVersion, header.UpdatedAt))
            : Result<ObservationPeriodView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The observation period has not opened in this program."));
    }
}
