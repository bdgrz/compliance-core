using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Services;

/// <summary>
///     Reads the authoritative current declaration of one provider from its own owner stream and the content store.
///     It replaces the tenant-wide register read: only the provider asked about is hydrated.
/// </summary>
public sealed class ProviderSource(IAggregateReader reader, IImmutableContentStore content)
{
    /// <summary>The current provider view, or null when the provider has no applied declaration.</summary>
    public async ValueTask<ProviderView?> GetAsync(Uuid tenantId, Uuid providerId, CancellationToken ct)
    {
        var owner = await reader.HydrateAsync(new Provider(tenantId, providerId), ct).ConfigureAwait(false);
        return owner.Current is { } current
            ? await ViewAsync(tenantId, providerId, current, ct).ConfigureAwait(false)
            : null;
    }

    /// <summary>The logical revision of the provider's owner; zero until its creation is applied.</summary>
    public async ValueTask<long> RevisionAsync(Uuid tenantId, Uuid providerId, CancellationToken ct) =>
        (await reader.HydrateAsync(new Provider(tenantId, providerId), ct).ConfigureAwait(false)).Revision;

    /// <summary>The view of one applied revision.</summary>
    public async ValueTask<ProviderView> ViewAsync(Uuid tenantId, Uuid providerId, NamedRecord.AppliedRecord applied,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(applied);
        var bytes = await content.ReadVerifiedAsync(tenantId.ToString(), applied.Content, ct).ConfigureAwait(false);
        var declared = JsonSerializer.Deserialize(bytes.Span, ComplianceCoreJsonContext.Default.ProviderContent)
            ?? throw new ImmutableContentIntegrityException("The provider content is empty.");
        return View(tenantId, providerId, applied.Revision, declared, applied.Actor, applied.ChangedAt);
    }

    /// <summary>The projected view of a provider revision.</summary>
    public static ProviderView View(Uuid tenantId, Uuid providerId, long revision, ProviderContent declared,
        Badger.Features.AccessControl.Models.ActorReference actor, DateTimeOffset recordedAt)
    {
        var normalized = ProviderRules.Normalize(declared);
        return new ProviderView(tenantId, providerId, revision, normalized, "manual", "active",
            ProviderRules.Unresolved(normalized), actor, recordedAt);
    }
}
