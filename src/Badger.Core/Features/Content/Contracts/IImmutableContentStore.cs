using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Content.Contracts;

/// <summary>
/// Realm-scoped, insert-if-absent storage for immutable, digest-verified content. A reference is only ever
/// returned after the bytes were published, and bytes are only ever returned after length, digest and schema
/// verified against the reference.
/// </summary>
public interface IImmutableContentStore
{
    /// <summary>
    /// Publishes the bytes under the content id. Writing identical bytes, media type and schema to an existing
    /// content id is idempotent and returns the same reference.
    /// </summary>
    /// <exception cref="ImmutableContentConflictException">The content id already holds different content.</exception>
    Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
        ReadOnlyMemory<byte> bytes, CancellationToken ct = default);

    /// <summary>Reads the bytes behind a reference, failing closed on any mismatch or missing or corrupt part.</summary>
    /// <exception cref="ImmutableContentIntegrityException">The stored content does not verify against the reference.</exception>
    Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
        CancellationToken ct = default);
}
