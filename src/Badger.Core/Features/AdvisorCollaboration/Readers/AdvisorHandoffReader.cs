using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.History;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Projections;
using Badger.Features.AdvisorCollaboration.Rules;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Models;
namespace Badger.Features.AdvisorCollaboration.Readers;

/// <summary>Composes exact immutable terms, selection and native history outside the handoff command owner.</summary>
public sealed class AdvisorHandoffReader(IAggregateReader reader, IImmutableContentStore content,
    IDomainEventReader events)
{
    public async ValueTask<AdvisorHandoffSnapshot> ReadAsync(Uuid tenantId, Uuid programId, Uuid handoffId,
        CancellationToken ct = default) =>
        await ReadAsync(await reader.HydrateAsync(new AdvisorHandoff(tenantId, programId, handoffId), ct)
            .ConfigureAwait(false), tenantId, ct).ConfigureAwait(false);

    public async ValueTask<AdvisorHandoffSnapshot> ReadAsync(AdvisorHandoff handoff, Uuid tenantId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(handoff);
        if (handoff.TenantId != tenantId)
            throw new ImmutableContentIntegrityException("The handoff content realm differs from its native owner.");
        var facts = await AdvisorNativeHistory.ReadAsync(handoff, events, ct).ConfigureAwait(false);
        if (handoff.CreatedFact is not { } created)
            return new AdvisorHandoffSnapshot(handoff, [], null, facts);
        var original = await AdvisorAuthored.ReadAsync(content, created, ct).ConfigureAwait(false);
        var expected = original.RecordVersions;
        var current = facts.Last(static value => value is AdvisorHandoffCreated or AdvisorHandoffSelectionRevised);
        if (current is AdvisorHandoffSelectionRevised revised)
            expected = (await AdvisorAuthored.ReadAsync(content, revised, ct).ConfigureAwait(false)).RecordVersions;
        var selection = await AdvisorContent.ReadAsync<IReadOnlyList<AdvisorRecordVersion>>(content, tenantId,
            handoff.SelectionManifest!, ct).ConfigureAwait(false);
        if (!AdvisorHandoffRules.ValidSelection(selection) || !selection.SequenceEqual(expected))
            throw new ImmutableContentIntegrityException("The current selection differs from its exact native authored request.");
        return new AdvisorHandoffSnapshot(handoff, selection, original.Purpose, facts);
    }

    internal async ValueTask<DomainEvent?> FindFactAsync(AdvisorHandoff handoff, Uuid eventId, CancellationToken ct)
    {
        var facts = await AdvisorNativeHistory.ReadAsync(handoff, events, ct).ConfigureAwait(false);
        return facts.SingleOrDefault(value => value.Metadata.EventId == eventId);
    }
}
