using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.History;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SourceUse.Readers;

/// <summary>
/// Finalizes source-use owners at the exact hydrated cut. Full transient validation protects unselected historical
/// fences as well as selected ones. Its inner reader is the original keyed registration, never this decorator.
/// </summary>
public sealed class SourceUseAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    /// <inheritdoc />
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        if (aggregate is not ISourceUseOwner source)
            return await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        source.Uses.BeginHydration();
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        var history = new SourceUseHistoryValidation(owner.Stream);
        if (owner.Version == 0 && owner.CommittedStreamPosition == 0)
        {
            source.Uses.Confirm(history, 0, 0);
            return owner;
        }
        var position = 0UL;
        var version = 0UL;
        var ids = new HashSet<Uuid>();
        await foreach (var record in events.ReadAsync(owner.Stream, 0, ct).ConfigureAwait(false))
        {
            if (record.ResourceOffset >= owner.CommittedStreamPosition)
                break;
            var metadata = record.Event.Metadata;
            if (record.Stream != owner.Stream || record.ResourceOffset != position || metadata.IsAudit ||
                metadata.AggregateId != owner.Id || metadata.AggregateVersion != checked(version + 1) ||
                metadata.EventId == Uuid.Empty || !ids.Add(metadata.EventId))
                throw new ImmutableContentIntegrityException("The source-use history has another exact owner, physical offset or metadata version.");
            history.ObserveOwnerFact(record.Event);
            if (SourceUseFactKinds.Classify(record.Event) is { } kind)
                history.Observe(kind.Purpose, kind.Granted, (ISourceUseFact)record.Event);
            position = checked(record.ResourceOffset + 1);
            version = metadata.AggregateVersion;
        }
        if (position != owner.CommittedStreamPosition || version != owner.Version)
            throw new ImmutableContentUnavailableException("The source-use owner's exact hydrated history cut is not visible yet.");
        ct.ThrowIfCancellationRequested();
        source.Uses.Confirm(history, owner.Version, owner.CommittedStreamPosition);
        return owner;
    }
}
