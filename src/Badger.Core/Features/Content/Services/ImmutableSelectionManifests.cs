using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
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
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Features.Content.Services;
namespace Badger.Features.Content.Services;

/// <summary>
/// Writes and reads complete immutable selections. The manifest names the stored JSON array, its item count and the
/// digest of its exact bytes, so a reader verifies that nothing was omitted, added or reordered. Items must be
/// registered in <see cref="ComplianceCoreJsonContext"/> as arrays.
/// </summary>
public static class ImmutableSelectionManifests
{
    /// <summary>Stores the items as one immutable JSON array and returns the manifest that covers all of them.</summary>
    public static async Task<ImmutableSelectionManifest> WriteSelectionAsync<T>(this IImmutableContentStore store,
        string realm, Uuid contentId, string itemSchema, IReadOnlyList<T> items, SelectionOrder order,
        CancellationToken ct = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemSchema);
        ArgumentNullException.ThrowIfNull(items);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(items.ToArray(), Info<T>());
        var reference = await store.WriteVerifiedAsync(realm, contentId, itemSchema,
            ImmutableContentStoreExtensions.JsonMediaType, bytes, ct).ConfigureAwait(false);
        return new ImmutableSelectionManifest(reference, itemSchema, items.Count, order, ContentDigest.Sha256(bytes));
    }

    /// <summary>Reads every item of the selection; any count, digest or schema mismatch fails closed.</summary>
    /// <exception cref="ImmutableContentIntegrityException">The stored selection does not match its manifest.</exception>
    public static async Task<IReadOnlyList<T>> ReadSelectionAsync<T>(this IImmutableContentStore store, string realm,
        ImmutableSelectionManifest manifest, CancellationToken ct = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(manifest);
        if (!string.Equals(manifest.Content.Schema, manifest.ItemSchema, StringComparison.Ordinal))
            throw new ImmutableContentIntegrityException("The selection content schema differs from its item schema.");
        var bytes = await store.ReadVerifiedAsync(realm, manifest.Content, ct).ConfigureAwait(false);
        if (!string.Equals(ContentDigest.Sha256(bytes.Span), manifest.ItemsSha256, StringComparison.Ordinal))
            throw new ImmutableContentIntegrityException("The selection items do not match the manifest digest.");
        IReadOnlyList<T>? items;
        try
        {
            items = JsonSerializer.Deserialize(bytes.Span, Info<T>()) as IReadOnlyList<T>;
        }
        catch (JsonException exception)
        {
            throw new ImmutableContentIntegrityException(
                $"The stored selection is not a valid {typeof(T).Name} array: {exception.Message}");
        }

        if (items is null || items.Count != manifest.Count)
            throw new ImmutableContentIntegrityException("The selection item count differs from its manifest.");
        return Array.AsReadOnly(items.ToArray());
    }

    /// <summary>Compatibility entry point for callers that write complete selections.</summary>
    public static Task<ImmutableSelectionManifest> WriteAsync<T>(IImmutableContentStore store, string realm,
        Uuid contentId, string itemSchema, IReadOnlyList<T> items, SelectionOrder order,
        CancellationToken ct = default) where T : notnull =>
        store.WriteSelectionAsync(realm, contentId, itemSchema, items, order, ct);

    /// <summary>Compatibility entry point for callers that read complete selections.</summary>
    public static Task<IReadOnlyList<T>> ReadAsync<T>(IImmutableContentStore store, string realm,
        ImmutableSelectionManifest manifest, CancellationToken ct = default) where T : notnull =>
        store.ReadSelectionAsync<T>(realm, manifest, ct);

    static JsonTypeInfo Info<T>() =>
        ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(T[]))
        ?? ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(IReadOnlyList<T>))
        ?? throw new InvalidOperationException($"No serialization metadata is registered for a selection of {typeof(T).FullName}.");
}
