using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Retention.Models;

/// <summary>Fails closed when a source still has combined-owner history for which no migration is selected.</summary>
static class ArtifactRetentionLegacyGuard
{
    public static async ValueTask<Result> RequireNoLegacyAsync(IDomainEventReader events, ArtifactRetentionSource source,
        CancellationToken ct)
    {
        var id = Uuid.CreateVersion5(source.TenantId, $"artifact_retention:{source.SourceKind}:{source.SourceId}");
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(source.TenantId.ToString(),
                           "artifact_retention"), EventCursor.Start, ct).ConfigureAwait(false))
            if (!record.Event.Metadata.IsAudit && record.Stream.Resource == id.ToString() &&
                record.Event is ArtifactRetentionBound or ArtifactRetentionBasisRecorded or ArtifactLegalHoldPlaced or ArtifactLegalHoldReleased)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "This source has combined retention history; its verified owner migration is required before retention decisions or reads.", true));
        return Result.Success;
    }
}
