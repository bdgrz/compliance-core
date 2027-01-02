using System.Runtime.CompilerServices;
using Badger.Features.Content.Services;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Models;
using Cntryl.Portia;

namespace Badger.Features.MethodologyTemplates.History;

/// <summary>Verifies one version owner's exact committed history before its state is used.</summary>
static class TemplateVersionApplicationHistory
{
    internal sealed record Snapshot(TemplateVersionApplicationOpened? Opened,
        TemplateVersionApplicationCompleted? Completed, ulong? CompletionOffset,
        IReadOnlyDictionary<string, TemplateEntryOutcome> Outcomes);

    public static async Task<Snapshot> ReadAsync(IDomainEventReader events, TemplateVersionApplication owner,
        CancellationToken ct = default)
    {
        var entries = new HashSet<string>(StringComparer.Ordinal);
        var proposals = new Dictionary<string, TemplateEntryProposalBase>(StringComparer.Ordinal);
        var outcomes = new Dictionary<string, TemplateEntryOutcome>(StringComparer.Ordinal);
        var ids = new HashSet<Uuid>();
        TemplateVersionApplicationOpened? opened = null;
        TemplateVersionApplicationCompleted? completed = null;
        ulong? completionOffset = null;
        ulong offset = 0;
        ulong version = 0;
        await foreach (var record in CapturedAsync(events, owner, ct).ConfigureAwait(false))
        {
            var fact = record.Event;
            var metadata = fact.Metadata;
            if (record.Stream != owner.Stream || record.ResourceOffset != offset ||
                metadata.EventId == Uuid.Empty || metadata.AggregateId != owner.Id || !ids.Add(metadata.EventId))
                throw Invalid("A version application history has another owner or physical prefix.");
            offset++;
            if (metadata.IsAudit)
                continue;
            if (metadata.AggregateVersion != ++version || completed is not null)
                throw Invalid("A version application history has an invalid logical version or a fact after completion.");
            switch (fact)
            {
                case TemplateVersionApplicationOpened value:
                    if (opened is not null || !Scope(owner, value.TenantId, value.ProgramId, value.TemplateId, value.TemplateVersion) ||
                        value.ApplicationEventId == Uuid.Empty || !TemplateVersionApplication.ValidEntries(value.EntryKeys))
                        throw Invalid("A version application opens once with an exact owner and entry set.");
                    opened = value;
                    entries.UnionWith(value.EntryKeys);
                    break;
                case TemplateEntryProposalPrepared value:
                    if (opened is null || !Scope(owner, value.TenantId, value.ProgramId, value.TemplateId, value.TemplateVersion) ||
                        value.ApplicationEventId != opened.ApplicationEventId || !TemplateVersionApplication.ValidProposal(value.ProposalBase) ||
                        !entries.Contains(value.ProposalBase.EntryKey) || outcomes.ContainsKey(value.ProposalBase.EntryKey) ||
                        !proposals.TryAdd(value.ProposalBase.EntryKey, value.ProposalBase))
                        throw Invalid("A proposal base must bind one listed nonterminal entry.");
                    break;
                case TemplateEntryOutcomeRecorded value:
                    if (opened is null || !Scope(owner, value.TenantId, value.ProgramId, value.TemplateId, value.TemplateVersion) ||
                        value.ApplicationEventId != opened.ApplicationEventId || !TemplateVersionApplication.ValidOutcome(value.Outcome) ||
                        !entries.Contains(value.Outcome.EntryKey) || !outcomes.TryAdd(value.Outcome.EntryKey, value.Outcome))
                        throw Invalid("An entry must have one valid outcome from its own application.");
                    break;
                case TemplateVersionApplicationCompleted value:
                    var counts = new TemplateApplicationOutcomeCounts(outcomes.Values.Count(item => item.Outcome == "created"),
                        outcomes.Values.Count(item => item.Outcome == "proposed"), outcomes.Values.Count(item => item.Outcome == "refused"));
                    if (opened is null || !Scope(owner, value.TenantId, value.ProgramId, value.TemplateId, value.TemplateVersion) ||
                        value.ApplicationEventId != opened.ApplicationEventId || value.ApplicationCommandId != opened.ApplicationCommandId ||
                        outcomes.Count != entries.Count || value.Counts != counts)
                        throw Invalid("Completion requires the exact outcome of every listed entry.");
                    completed = value;
                    completionOffset = record.ResourceOffset;
                    break;
                default:
                    throw Invalid("A version application history contains an unsupported fact.");
            }
        }
        if (offset != owner.CommittedStreamPosition || version != owner.Version)
            throw new ImmutableContentUnavailableException("The exact version application history is not visible yet.");
        if (owner.IsOpened != (opened is not null) || owner.ApplicationEventId != (opened?.ApplicationEventId ?? Uuid.Empty) ||
            owner.ApplicationCommandId != (opened?.ApplicationCommandId ?? Uuid.Empty) || owner.IsCompleted != (completed is not null) ||
            !owner.Entries.SetEquals(entries) || owner.ProposalBases.Count != proposals.Count || owner.Outcomes.Count != outcomes.Count ||
            proposals.Any(pair => !owner.ProposalBases.TryGetValue(pair.Key, out var value) || value != pair.Value) ||
            outcomes.Any(pair => !owner.Outcomes.TryGetValue(pair.Key, out var value) || value != pair.Value))
            throw Invalid("The hydrated version application differs from its verified history.");
        return new Snapshot(opened, completed, completionOffset, outcomes);
    }

    // Stops at the captured cut without asking the source for a record beyond it.
    static async IAsyncEnumerable<DomainEventRecord> CapturedAsync(IDomainEventReader events,
        TemplateVersionApplication owner, [EnumeratorCancellation] CancellationToken ct)
    {
        if (owner.CommittedStreamPosition == 0)
            yield break;
        ulong read = 0;
        await foreach (var record in events.ReadAsync(owner.Stream, 0, ct).ConfigureAwait(false))
        {
            yield return record;
            if (++read == owner.CommittedStreamPosition)
                yield break;
        }
    }

    static bool Scope(TemplateVersionApplication owner, Uuid tenant, Uuid program, Uuid template, long version) =>
        owner.TenantId == tenant && owner.ProgramId == program && owner.TemplateId == template && owner.TemplateVersion == version;

    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
