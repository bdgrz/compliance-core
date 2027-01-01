using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Risks.Readers;

public sealed class RiskDraftReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async ValueTask<RiskDraftReadSnapshot> ReadAsync(Uuid tenant, Uuid risk, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskDraft(tenant, risk), ct).ConfigureAwait(false);
        return await ReadAsync(owner, owner.ProgramId, ct).ConfigureAwait(false);
    }
    public async ValueTask<RiskDraftRules> RulesAsync(Uuid tenant, Uuid risk, CancellationToken ct = default) =>
        (await ReadAsync(tenant, risk, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<RiskDraftRules> RulesAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct = default) =>
        (await ReadAsync(tenant, program, risk, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<RiskDraftReadSnapshot> ReadAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct = default) =>
        await ReadAsync(await reader.HydrateAsync(new RiskDraft(tenant, risk), ct).ConfigureAwait(false), program, ct).ConfigureAwait(false);
    internal async ValueTask<RiskDraftReadSnapshot> ReadAsync(RiskDraft owner, Uuid program, CancellationToken ct)
    {
        if (owner.Header is null || owner.ProgramId != program)
            return new(owner, new RiskDraftRules(owner.TenantId, owner.Id), null);
        var selected = await content.ReadJsonAsync<RiskDraftRevisionView>(owner.TenantId.ToString(), owner.CurrentContent!, ct).ConfigureAwait(false);
        if (selected is null || owner.CurrentContent!.Schema != RiskDraftFactContent.Schema || RiskDraftFactContent.Header(selected) != owner.Header ||
            RiskDraftRules.Validate(selected.Identifier, selected.Content) is not null ||
            ContentDigest.OfJson(selected.Content) != ContentDigest.OfJson(RiskDraftRules.Clean(selected.Content)))
            throw new ImmutableContentIntegrityException("The risk draft current narrative differs from its native owner cut.");
        return new(owner, RiskDraftRules.FromCurrent(selected, owner.TenantId, owner.Id), selected);
    }
    public async ValueTask ValidateFactAsync(DomainEvent value, CancellationToken ct = default)
    {
        RiskDraftFactContent.ValidateNative(value);
        var candidate = (IRiskDraftFact)value;
        var metadata = RiskDraftFactContent.Metadata(value);
        var stream = candidate.Operation.Owner;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(stream.Realm, stream.Area, stream.Resource), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.IsAudit || record.Event.Metadata.EventId != metadata.EventId)
                continue;
            if (record.Stream != stream || record.Event.GetType() != value.GetType() || record.Event is not IRiskDraftFact stored ||
                record.Event.Metadata != metadata || stored.Header != candidate.Header || stored.Content != candidate.Content ||
                stored.NativeSequence != candidate.NativeSequence || stored.Operation != candidate.Operation ||
                stored.FirstResponse != candidate.FirstResponse || stored.OperationResult != candidate.OperationResult)
                throw new ImmutableContentIntegrityException("The risk draft projection source differs from its exact committed native fact.");
            await RiskDraftFactContent.ReadAsync(content, stored, ct).ConfigureAwait(false);
            return;
        }
        throw new ImmutableContentUnavailableException("The exact committed risk draft source is not visible yet.");
    }
    public async ValueTask<IReadOnlyList<RiskDraftRevisionView>> ReadRevisionsAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskDraft(tenant, risk), ct).ConfigureAwait(false);
        if (!owner.IsCreated || owner.ProgramId != program)
            return [];
        var result = new List<RiskDraftRevisionView>();
        var sequence = 0L;
        var position = 0UL;
        var ids = new HashSet<Uuid>();
        IRiskDraftFact? last = null;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString(), RiskDraft.Area, risk.ToString()), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.IsAudit)
                continue;
            var metadata = RiskDraftFactContent.Metadata(record.Event);
            if (metadata.AggregateVersion <= position || !ids.Add(metadata.EventId) || record.Stream != owner.Stream || record.Event is not IRiskDraftFact fact || fact.Header is not { } header ||
                header.TenantId != tenant || header.ProgramId != program || header.RiskId != risk || header.Revision != sequence + 1 ||
                fact.NativeSequence != sequence + 1 || record.Event.Metadata.AggregateId != risk || record.Event.Metadata.EventId == Uuid.Empty ||
                record.Event.Metadata.AggregateVersion == 0)
                throw new ImmutableContentIntegrityException("The risk draft history has another exact native owner sequence.");
            if (fact.NativeSequence > owner.NativeSequence)
                break;
            result.Add(await RiskDraftFactContent.ReadAsync(content, fact, ct).ConfigureAwait(false));
            last = fact;
            sequence = fact.NativeSequence;
            position = metadata.AggregateVersion;
            if (sequence == owner.NativeSequence)
                break;
        }
        if (last is null || sequence != owner.NativeSequence)
            throw new ImmutableContentUnavailableException("The risk draft exact native history cut is not visible yet.");
        if (last.Header != owner.Header || last.Content != owner.CurrentContent)
            throw new ImmutableContentIntegrityException("The risk draft history differs from its hydrated current authority.");
        return result.AsReadOnly();
    }
}
