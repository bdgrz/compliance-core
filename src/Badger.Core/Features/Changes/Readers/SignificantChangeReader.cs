using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Contracts;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Persistence;
using Badger.Features.Changes.Projections;
using Badger.Features.Changes.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Changes.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Changes.Readers;

/// <summary>Reconstructs exact verified business content at a native owner cut or recorded-through receipt cut.</summary>
public sealed class SignificantChangeReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, INativeEventReceiptReader? receipts = null)
{
    public async ValueTask<SignificantChangeReadSnapshot> ReadAsync(Uuid tenantId, Uuid programId, Uuid changeId,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new SignificantChange(tenantId, programId, changeId), ct).ConfigureAwait(false);
        return await ReadAsync(owner, programId, null, ct).ConfigureAwait(false);
    }
    public async ValueTask<SignificantChangeRules> RulesAsync(Uuid tenantId, Uuid programId, Uuid changeId, CancellationToken ct = default) =>
        (await ReadAsync(tenantId, programId, changeId, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<SignificantChangeReadSnapshot> ReadThroughAsync(Uuid tenantId, Uuid programId, Uuid changeId,
        DateTimeOffset recordedThrough, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new SignificantChange(tenantId, programId, changeId), ct).ConfigureAwait(false);
        return await ReadAsync(owner, programId, recordedThrough, ct).ConfigureAwait(false);
    }
    internal ValueTask<SignificantChangeReadSnapshot> ReadAsync(SignificantChange owner, Uuid programId, CancellationToken ct) =>
        ReadAsync(owner, programId, null, ct);
    async ValueTask<SignificantChangeReadSnapshot> ReadAsync(SignificantChange owner, Uuid programId,
        DateTimeOffset? through, CancellationToken ct)
    {
        var rules = new SignificantChangeRules(owner.TenantId, programId, owner.Id);
        if (owner.Header is null || owner.ProgramId != programId)
            return new(owner, rules);
        var sequence = 0L;
        ISignificantChangeFact? last = null;
        var observedSequence = 0L;
        var excluded = false;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(owner.TenantId.ToString(),
            SignificantChange.Area, owner.Id.ToString()), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.IsAudit)
                continue;
            if (record.Event is not ISignificantChangeFact fact || fact.NativeSequence != observedSequence + 1 ||
                record.Stream != owner.Stream || fact.Header.ProgramId != programId)
                throw new ImmutableContentIntegrityException("The change history has another native sequence, scope or receipt order.");
            if (fact.NativeSequence > owner.NativeSequence)
                break;
            observedSequence = fact.NativeSequence;
            if (through is { } cutoff)
            {
                if (receipts is null)
                    throw new ImmutableContentUnavailableException("The exact broker receipt reader is not configured for this recorded-through query.");
                var recordedAt = await receipts.RecordedAtAsync(record, ct).ConfigureAwait(false);
                if (recordedAt > cutoff)
                { excluded = true; continue; }
                if (excluded)
                    throw new ImmutableContentIntegrityException("The broker receipt cutoff does not select a complete causal prefix of the owner history.");
            }
            var mutation = await content.ReadJsonAsync<SignificantChangeMutation>(owner.TenantId.ToString(), fact.Change, ct).ConfigureAwait(false);
            var body = await content.ReadJsonAsync<SignificantChangeView>(owner.TenantId.ToString(), fact.CurrentContent, ct).ConfigureAwait(false);
            if (fact.Change.Schema != SignificantChangeContentStore.ChangeSchema || fact.CurrentContent.Schema != SignificantChangeContentStore.BodySchema ||
                mutation.Kind != fact.Operation.CommandKind || fact.ChangeCount != (mutation.Changed ? 1 : 0) ||
                !SignificantChangeContentStore.ValidMutation(rules.Current, body, mutation) ||
                SignificantChangeContentStore.Header(body) != fact.Header)
                throw new ImmutableContentIntegrityException("The change immutable body differs from its native transition or authority.");
            SignificantChangeContentStore.Apply(rules, mutation);
            sequence = fact.NativeSequence;
            last = fact;
        }
        if (observedSequence != owner.NativeSequence)
            throw new ImmutableContentUnavailableException("The complete captured native source cut is not readable yet.");
        if (through is null && (sequence != owner.NativeSequence || last is null || last.Header != owner.Header || last.CurrentContent != owner.CurrentContent))
            throw new ImmutableContentUnavailableException("The complete exact native change cut is not readable yet.");
        return new(owner, rules);
    }
}
