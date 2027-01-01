using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NativeOperations.Services;

/// <summary>Freezes and replays the first response of a root native admission as verified immutable content.</summary>
public static class FirstResponses
{
    /// <summary>Schema of the frozen descriptor.</summary>
    public const string Schema = "first-response-descriptor.v1";

    /// <summary>
    /// Writes the descriptor before the accepting append. Each candidate gets its own content id: two equal intents
    /// racing may freeze different candidates, and only the winner's reference survives on the native fact.
    /// </summary>
    public static Task<ImmutableContentRef> FreezeAsync(IImmutableContentStore store, string realm,
        FirstResponseDescriptor descriptor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(descriptor);
        return store.WriteJsonAsync(realm, Uuid.CreateVersion4(), Schema, descriptor, ct);
    }

    /// <summary>Reads the exact frozen descriptor; any schema, digest or content mismatch fails closed.</summary>
    public static Task<FirstResponseDescriptor> ReplayAsync(IImmutableContentStore store, string realm,
        ImmutableContentRef reference, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(reference);
        if (!string.Equals(reference.Schema, Schema, StringComparison.Ordinal))
            throw new ImmutableContentIntegrityException("The referenced content is not a first response descriptor.");
        return store.ReadJsonAsync<FirstResponseDescriptor>(realm, reference, ct);
    }
}
