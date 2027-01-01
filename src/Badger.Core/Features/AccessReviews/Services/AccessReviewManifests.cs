using System.Collections.Concurrent;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessReviews.Services;

/// <summary>
///     Indexes the complete immutable manifests of a launch and of a completion by item. A manifest is
///     digest-addressed and never changes, so its index is cached per content reference; the launch fan-out and the
///     completion process address every item of a campaign and must not read the whole manifest once per item.
/// </summary>
public sealed class AccessReviewManifests(IImmutableContentStore content)
{
    const int MaximumCached = 16;

    readonly ConcurrentDictionary<(string Realm, string Kind, ImmutableContentRef Content, ImmutableSelectionManifest? Selection), object> _indexes = new();

    /// <summary>The frozen item views of a launch by item id.</summary>
    public async Task<IReadOnlyDictionary<Uuid, AccessReviewItemView>> ItemsAsync(string realm,
        ImmutableContentRef reference, CancellationToken ct = default)
    {
        var key = (realm, nameof(ItemsAsync), reference, (ImmutableSelectionManifest?)null);
        if (_indexes.TryGetValue(key, out var cached))
            return (IReadOnlyDictionary<Uuid, AccessReviewItemView>)cached;
        var items = await content.ReadJsonAsync<IReadOnlyList<AccessReviewItemView>>(realm, reference, ct)
            .ConfigureAwait(false);
        var index = Index(items, static item => item.ItemId);
        Remember(key, index);
        return index;
    }

    /// <summary>The frozen creation intent reference of every item of a launch by item id.</summary>
    public async Task<IReadOnlyDictionary<Uuid, ImmutableContentRef>> IntentsAsync(string realm,
        ImmutableContentRef reference, CancellationToken ct = default)
    {
        var key = (realm, nameof(IntentsAsync), reference, (ImmutableSelectionManifest?)null);
        if (_indexes.TryGetValue(key, out var cached))
            return (IReadOnlyDictionary<Uuid, ImmutableContentRef>)cached;
        var manifest = await content.ReadJsonAsync<AccessReviewItemIntentManifest>(realm, reference, ct)
            .ConfigureAwait(false);
        IReadOnlyDictionary<Uuid, ImmutableContentRef> index = Index(manifest.Selections, static selection => selection.ItemId)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value.Intent);
        Remember(key, index);
        return index;
    }

    /// <summary>The pinned source requirements of a completion by the item resource of each requirement.</summary>
    public async Task<IReadOnlyDictionary<string, SourceUseRequirement>> RequirementsAsync(string realm,
        ImmutableSelectionManifest manifest, CancellationToken ct = default)
    {
        var key = (realm, nameof(RequirementsAsync), manifest.Content, (ImmutableSelectionManifest?)manifest);
        if (_indexes.TryGetValue(key, out var cached))
            return (IReadOnlyDictionary<string, SourceUseRequirement>)cached;
        Check(manifest, AccessReviewContent.SourceUseItemSchema);
        var requirements = await ImmutableSelectionManifests.ReadAsync<SourceUseRequirement>(content, realm, manifest,
            ct).ConfigureAwait(false);
        RequireOrder(requirements.Select(static value => value.SourceOwner.Resource));
        var index = Index(requirements, static requirement => requirement.SourceOwner.Resource);
        Remember(key, index);
        return index;
    }

    /// <summary>The frozen item intents of a bulk decision by the item stream resource of each selected item.</summary>
    public async Task<IReadOnlyDictionary<string, BulkAccessDecisionItemIntent>> BulkItemsAsync(string realm,
        ImmutableSelectionManifest manifest, CancellationToken ct = default)
    {
        var key = (realm, nameof(BulkItemsAsync), manifest.Content, (ImmutableSelectionManifest?)manifest);
        if (_indexes.TryGetValue(key, out var cached))
            return (IReadOnlyDictionary<string, BulkAccessDecisionItemIntent>)cached;
        Check(manifest, BulkAccessDecisionItemIntent.Schema);
        var items = await ImmutableSelectionManifests.ReadAsync<BulkAccessDecisionItemIntent>(content, realm, manifest,
            ct).ConfigureAwait(false);
        RequireOrder(items.Select(static value => value.ItemOwner.Resource));
        var index = Index(items, static item => item.ItemOwner.Resource);
        Remember(key, index);
        return index;
    }

    /// <summary>The admitted bulk decision batches a completion drains, by the id of each selected item.</summary>
    public async Task<IReadOnlyDictionary<Uuid, IReadOnlyList<AccessReviewAdmittedBatchSelection>>> DrainsAsync(
        string realm, ImmutableSelectionManifest manifest, CancellationToken ct = default)
    {
        var key = (realm, nameof(DrainsAsync), manifest.Content, (ImmutableSelectionManifest?)manifest);
        if (_indexes.TryGetValue(key, out var cached))
            return (IReadOnlyDictionary<Uuid, IReadOnlyList<AccessReviewAdmittedBatchSelection>>)cached;
        Check(manifest, AccessReviewContent.AdmittedChildrenSchema);
        var selections = await ImmutableSelectionManifests.ReadAsync<AccessReviewAdmittedBatchSelection>(content,
            realm, manifest, ct).ConfigureAwait(false);
        if (selections.Select(static selection => (selection.ItemId, selection.DecisionBatchId)).Distinct().Count() != selections.Count)
            throw new ImmutableContentIntegrityException("The drained selection repeats an item/batch admission.");
        IReadOnlyDictionary<Uuid, IReadOnlyList<AccessReviewAdmittedBatchSelection>> index = selections
            .GroupBy(static selection => selection.ItemId)
            .ToDictionary(static group => group.Key, static group => (IReadOnlyList<AccessReviewAdmittedBatchSelection>)[.. group]);
        Remember(key, index);
        return index;
    }

    /// <summary>
    ///     The canonical targets of a completion: every launched item that the completion pinned, ordered by the item
    ///     stream key. The caller compares the count with the pinned set to prove no item is omitted.
    /// </summary>
    public async Task<IReadOnlyList<string>> CompletionTargetsAsync(Uuid tenantId, Uuid campaignId,
        AccessReviewCampaignLaunched launched, ClosureIntent intent, CancellationToken ct = default)
    {
        var realm = AccessReviewContent.Realm(tenantId);
        var items = await ItemsAsync(realm, launched.ItemsManifest, ct).ConfigureAwait(false);
        var requirements = await RequirementsAsync(realm, intent.SourceUses, ct).ConfigureAwait(false);
        return [.. items.Keys.Select(itemId => AccessReviewCompletionTarget.Of(tenantId, campaignId, itemId))
            .Where(target => requirements.ContainsKey(target.Resource))
            .OrderBy(static target => target.Resource, Badger.Features.Kernel.Services.StreamKeyOrder.Instance)
            .Select(static target => target.ToString())];
    }

    static void Check(ImmutableSelectionManifest manifest, string schema)
    {
        if (manifest.ItemSchema != schema || manifest.Order != SelectionOrder.CanonicalKey)
            throw new ImmutableContentIntegrityException("The selection has another schema or ordering contract.");
    }

    static void RequireOrder(IEnumerable<string> keys)
    {
        string? previous = null;
        foreach (var key in keys)
        {
            if (previous is not null && Badger.Features.Kernel.Services.StreamKeyOrder.Instance.Compare(previous, key) >= 0)
                throw new ImmutableContentIntegrityException("The complete selection is not in unique canonical owner order.");
            previous = key;
        }
    }

    static Dictionary<TKey, TValue> Index<TKey, TValue>(IEnumerable<TValue> values, Func<TValue, TKey> keyOf)
        where TKey : notnull
    {
        var result = new Dictionary<TKey, TValue>();
        foreach (var value in values)
            if (!result.TryAdd(keyOf(value), value))
                throw new ImmutableContentIntegrityException("The complete immutable manifest repeats a selected identity.");
        return result;
    }

    void Remember((string Realm, string Kind, ImmutableContentRef Content, ImmutableSelectionManifest? Selection) key, object index)
    {
        if (_indexes.Count >= MaximumCached)
            _indexes.Clear();
        _indexes[key] = index;
    }
}
