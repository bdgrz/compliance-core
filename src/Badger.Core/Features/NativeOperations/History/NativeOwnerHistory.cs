using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.NativeOperations.History;

/// <summary>Verifies immutable history at a hydrated compact owner's exact physical and native cut.</summary>
public static class NativeOwnerHistory
{
    /// <summary>Reads only the committed cut captured by the owner, including audits in physical offset accounting.</summary>
    public static async Task<IReadOnlyList<TFact>> ReadAsync<TFact>(IDomainEventReader events, Aggregate owner,
        CancellationToken ct = default) where TFact : DomainEvent
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(owner);
        var through = owner.CommittedStreamPosition;
        if (through == 0)
            return [];
        var facts = new List<TFact>();
        var eventIds = new HashSet<Uuid>();
        ulong offset = 0;
        ulong version = 0;
        await foreach (var record in events.ReadAsync(owner.Stream, 0, ct).ConfigureAwait(false))
        {
            if (offset == through)
                break;
            var fact = record.Event;
            var metadata = fact.Metadata;
            if (record.Stream != owner.Stream || record.ResourceOffset != offset ||
                metadata.EventId == Uuid.Empty || metadata.AggregateId != owner.Id ||
                !eventIds.Add(metadata.EventId))
                throw new ImmutableContentIntegrityException("The native history has another source identity or physical prefix.");
            offset++;
            if (metadata.IsAudit)
                continue;
            if (fact is not TFact typed || metadata.AggregateVersion != ++version)
                throw new ImmutableContentIntegrityException("The native history has another fact type or logical version.");
            facts.Add(typed);
            if (offset == through)
                break;
        }
        if (offset != through || version != owner.Version)
            throw new ImmutableContentUnavailableException("The exact hydrated native history cut is not visible yet.");
        return facts;
    }

    /// <summary>Requires a root fact to retain its exact first, affected and revision owner and original revision.</summary>
    public static bool IsOwnRoot(Aggregate owner, OperationProvenance operation, string commandKind,
        ulong? expectedRevision) => operation.LogicalId != Uuid.Empty &&
        operation.RootOperationId == operation.LogicalId && operation.CausationEventId is null &&
        operation.CommandKind == commandKind && operation.Owner == owner.Stream &&
        (operation.FirstOwner ?? operation.Owner) == owner.Stream && operation.AffectedOwner == owner.Stream &&
        operation.ExpectedRevisionOwner == owner.Stream && operation.OriginalExpectedRevision == expectedRevision &&
        operation.Episode == RootOperation.InitialEpisode && operation.AuthoredIntentSha256.Length == 64 &&
        operation.AuthoredIntentSha256.All(Uri.IsHexDigit) && operation.AcceptedAt != default;
}
