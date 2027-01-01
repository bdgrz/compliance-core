using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SourceUse.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Services;

/// <summary>Resolves the source owner that holds one required source use of an engagement operation.</summary>
static class EngagementUseOwners
{
    /// <summary>
    ///     Hydrates the owner of <paramref name="stream" />, or returns null when the area is not a source use owner.
    ///     The duty designation is scoped by the original actor of the frozen header, who is the partner.
    /// </summary>
    public static async ValueTask<ISourceUseOwner?> HydrateAsync(IAggregateReader reader, EventStreamAddress stream,
        DurableIntentHeader header, Uuid tenantId, ReservationKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(header);
        switch (stream.Area)
        {
            case ClientServiceIndependence.Area:
                return await reader.HydrateAsync(new ClientServiceIndependence(tenantId).ForSourceUses(key), ct).ConfigureAwait(false);
            case FirmStaffRecord.Area when Uuid.TryParse(stream.Resource, out var staffId):
                return await reader.HydrateAsync(new FirmStaffRecord(staffId).ForSourceUses(key), ct).ConfigureAwait(false);
            case FirmProfessionalDutyDesignation.Area when Uuid.TryParse(header.OriginalActor.Id, out var userId):
                return await reader.HydrateAsync(new FirmProfessionalDutyDesignation(userId,
                    FirmProfessionalDuty.EngagementPartner, tenantId).ForSourceUses(key), ct).ConfigureAwait(false);
            case IndependenceRuleCatalog.Area:
                return await reader.HydrateAsync(new IndependenceRuleCatalog().ForSourceUses(key), ct).ConfigureAwait(false);
            case IndependenceRuleRatificationCatalog.Area:
                return await reader.HydrateAsync(new IndependenceRuleRatificationCatalog().ForSourceUses(key), ct).ConfigureAwait(false);
            default:
                return null;
        }
    }
}
